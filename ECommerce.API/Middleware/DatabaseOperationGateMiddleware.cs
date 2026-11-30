using ECommerce.API.Services;

namespace ECommerce.API.Middleware;

/// <summary>
/// Holds a shared database-operation lease for the lifetime of each request. The reset
/// endpoint obtains the exclusive lease itself; liveness remains available during reset.
/// </summary>
public sealed class DatabaseOperationGateMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IDatabaseOperationGate operationGate)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<DatabaseOperationGateBypassMetadata>() is not null)
        {
            await next(context);
            return;
        }

        using var lease = await operationGate.EnterOperationAsync(context.RequestAborted);
        await next(context);
    }
}
