using System.Security.Cryptography;
using System.Text;
using ECommerce.API.Options;
using Microsoft.Extensions.Options;

namespace ECommerce.API.Services;

public static class DevelopmentDatabaseResetEndpoint
{
    public const string Route = "/api/development/database/reset";
    public const string SecretHeaderName = "X-Development-Reset-Token";

    public static void MapDevelopmentDatabaseResetEndpoint(this WebApplication app)
    {
        app.MapPost(Route, HandleAsync)
            .AllowAnonymous()
            .WithMetadata(new DatabaseOperationGateBypassMetadata())
            .WithTags("Development Database")
            .WithName("ResetDevelopmentDatabase")
            .Produces<DevelopmentDatabaseResetResult>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);
    }

    private static async Task<IResult> HandleAsync(
        HttpContext context,
        IDatabaseOperationGate operationGate,
        DevelopmentDatabaseResetService resetService,
        IOptions<DevelopmentDatabaseResetOptions> resetOptions,
        ILogger<DevelopmentDatabaseResetService> logger)
    {
        var suppliedToken = context.Request.Headers[SecretHeaderName].ToString();
        if (!HasValidToken(suppliedToken, resetOptions.Value.Secret))
        {
            return Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Unauthorized",
                detail: "A valid Development database reset token is required.");
        }

        var operationId = Guid.NewGuid();
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(resetOptions.Value.OperationTimeoutSeconds));

        IDisposable? resetLease;
        try
        {
            // The timeout covers both draining in-flight operations and the destructive reset.
            // It is deliberately independent of RequestAborted once a valid reset is accepted.
            resetLease = await operationGate.TryEnterResetAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            logger.LogWarning(
                "Development database reset {OperationId} timed out while waiting for active database operations to finish.",
                operationId);

            return CreateTimeoutProblem(operationId);
        }

        if (resetLease is null)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Database reset already in progress",
                detail: "Another database reset operation is already running. Retry after it completes.");
        }

        using (resetLease)
        {
            var destructiveResetStarted = false;
            try
            {
                timeout.Token.ThrowIfCancellationRequested();
                var result = await resetService.ResetAsync(
                    operationId,
                    timeout.Token,
                    () => destructiveResetStarted = true);
                operationGate.MarkResetSucceeded();
                return Results.Ok(result);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                if (destructiveResetStarted)
                    operationGate.MarkResetFailed();

                logger.LogError(
                    "Development database reset {OperationId} exceeded its configured operation timeout.",
                    operationId);

                return CreateTimeoutProblem(operationId);
            }
            catch (Exception exception)
            {
                if (destructiveResetStarted)
                    operationGate.MarkResetFailed();

                logger.LogError(
                    exception,
                    "Development database reset {OperationId} failed.",
                    operationId);

                return Results.Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Database reset failed",
                    detail: $"The reset failed. Check API logs using operation ID {operationId}.",
                    extensions: new Dictionary<string, object?> { ["operationId"] = operationId });
            }
        }
    }

    private static IResult CreateTimeoutProblem(Guid operationId)
        => Results.Problem(
            statusCode: StatusCodes.Status504GatewayTimeout,
            title: "Database reset timed out",
            detail: $"The reset did not finish within the configured timeout. Operation ID: {operationId}.",
            extensions: new Dictionary<string, object?> { ["operationId"] = operationId });

    private static bool HasValidToken(string suppliedToken, string expectedToken)
    {
        if (string.IsNullOrEmpty(suppliedToken) ||
            string.IsNullOrEmpty(expectedToken) ||
            suppliedToken.Length > 512)
        {
            return false;
        }

        var suppliedBytes = Encoding.UTF8.GetBytes(suppliedToken);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedToken);

        return suppliedBytes.Length == expectedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(suppliedBytes, expectedBytes);
    }
}
