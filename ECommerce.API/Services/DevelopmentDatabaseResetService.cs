using ECommerce.API.Options;
using ECommerce.Infrastructure.Identity;
using ECommerce.Infrastructure.Persistence;
using ECommerce.Infrastructure.Persistence.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ECommerce.API.Services;

public sealed class DevelopmentDatabaseResetService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IOptions<DevelopmentDatabaseResetOptions> resetOptions,
    ILogger<DevelopmentDatabaseResetService> logger)
{
    public async Task<DevelopmentDatabaseResetResult> ResetAsync(
        Guid operationId,
        CancellationToken cancellationToken,
        Action? onDestructiveResetStarted = null)
    {
        var startedAtUtc = DateTimeOffset.UtcNow;
        var options = resetOptions.Value;
        var connectionString = configuration.GetConnectionString("ECommerceDb");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:ECommerceDb is not configured.");

        var targetConnection = new NpgsqlConnectionStringBuilder(connectionString);
        var targetDatabaseName = targetConnection.Database;
        if (string.IsNullOrWhiteSpace(targetDatabaseName))
            throw new InvalidOperationException("The configured ECommerceDb connection string must specify a database name.");

        ValidateTargetDatabase(targetConnection, options);

        logger.LogWarning(
            "Development database reset {OperationId} started for database {DatabaseName}.",
            operationId,
            targetDatabaseName);

        // Every API request and database-using hosted worker has left the shared gate before
        // this method is called. Clear this process' idle pools, then terminate remaining
        // sessions owned by other local tools before EF Core drops the database.
        NpgsqlConnection.ClearAllPools();
        await TerminateDatabaseSessionsAsync(
            targetConnection,
            targetDatabaseName,
            options.AdminDatabaseName,
            cancellationToken);
        NpgsqlConnection.ClearAllPools();

        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var dbContext = services.GetRequiredService<ECommerceDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        await dbContext.Database.CloseConnectionAsync();
        onDestructiveResetStarted?.Invoke();
        var databaseDeleted = await dbContext.Database.EnsureDeletedAsync(cancellationToken);

        // MigrateAsync creates the missing database and applies the complete migration chain.
        await dbContext.Database.MigrateAsync(cancellationToken);
        await DatabaseSeeder.SeedRolesAsync(roleManager);
        await DatabaseSeeder.SeedDevelopmentDataAsync(dbContext, userManager, cancellationToken);

        var appliedMigrations = await dbContext.Database.GetAppliedMigrationsAsync(cancellationToken);
        var seedSummary = new DevelopmentDatabaseSeedSummary(
            Users: await userManager.Users.CountAsync(cancellationToken),
            Roles: await roleManager.Roles.CountAsync(cancellationToken),
            Brands: await dbContext.Brands.CountAsync(cancellationToken),
            Categories: await dbContext.Categories.CountAsync(cancellationToken),
            Products: await dbContext.Products.CountAsync(cancellationToken),
            ProductVariants: await dbContext.ProductVariants.CountAsync(cancellationToken),
            ProductImages: await dbContext.ProductImages.CountAsync(cancellationToken),
            SellerOffers: await dbContext.SellerOffers.CountAsync(cancellationToken));

        var completedAtUtc = DateTimeOffset.UtcNow;
        logger.LogWarning(
            "Development database reset {OperationId} completed. DatabaseDeleted={DatabaseDeleted}, " +
            "AppliedMigrations={AppliedMigrationCount}, SeededUsers={UserCount}, SeededProducts={ProductCount}.",
            operationId,
            databaseDeleted,
            appliedMigrations.Count(),
            seedSummary.Users,
            seedSummary.Products);

        return new DevelopmentDatabaseResetResult(
            operationId,
            "completed",
            targetDatabaseName,
            databaseDeleted,
            appliedMigrations.Count(),
            startedAtUtc,
            completedAtUtc,
            seedSummary);
    }

    private static void ValidateTargetDatabase(
        NpgsqlConnectionStringBuilder connection,
        DevelopmentDatabaseResetOptions options)
    {
        if (!options.HasValidConfiguration)
            throw new InvalidOperationException("Development database reset configuration is invalid.");

        if (!string.Equals(
                connection.Database,
                options.ExpectedDatabaseName,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The configured ECommerceDb database does not match DevelopmentDatabaseReset:ExpectedDatabaseName.");
        }

        if (string.IsNullOrWhiteSpace(connection.Database) ||
            string.Equals(connection.Database, options.AdminDatabaseName, StringComparison.OrdinalIgnoreCase) ||
            connection.Database.StartsWith("template", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The configured database is not an eligible Development database.");
        }
    }

    private static async Task TerminateDatabaseSessionsAsync(
        NpgsqlConnectionStringBuilder targetConnection,
        string targetDatabaseName,
        string adminDatabaseName,
        CancellationToken cancellationToken)
    {
        var adminConnection = new NpgsqlConnectionStringBuilder(targetConnection.ConnectionString)
        {
            Database = adminDatabaseName,
            Pooling = false
        };

        await using var connection = new NpgsqlConnection(adminConnection.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var terminateCommand = new NpgsqlCommand(
            """
            SELECT COALESCE(bool_and(pg_terminate_backend(pid)), TRUE)
            FROM pg_stat_activity
            WHERE datname = @databaseName
              AND pid <> pg_backend_pid();
            """,
            connection);
        terminateCommand.Parameters.AddWithValue("databaseName", targetDatabaseName);

        await using var remainingSessionsCommand = new NpgsqlCommand(
            """
            SELECT COUNT(*)
            FROM pg_stat_activity
            WHERE datname = @databaseName
              AND pid <> pg_backend_pid();
            """,
            connection);
        remainingSessionsCommand.Parameters.AddWithValue("databaseName", targetDatabaseName);

        // pg_terminate_backend signals a session; it does not guarantee the backend has
        // exited by the time the function returns. Poll until PostgreSQL reports no sessions.
        while (true)
        {
            var allTerminationSignalsSent = await terminateCommand.ExecuteScalarAsync(cancellationToken);
            if (allTerminationSignalsSent is not true)
            {
                throw new InvalidOperationException(
                    "PostgreSQL could not terminate one or more active database sessions.");
            }

            var remainingSessions = Convert.ToInt64(
                await remainingSessionsCommand.ExecuteScalarAsync(cancellationToken));
            if (remainingSessions == 0)
                return;

            await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
        }
    }
}

public sealed record DevelopmentDatabaseResetResult(
    Guid OperationId,
    string Status,
    string Database,
    bool DatabaseDeleted,
    int AppliedMigrationCount,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset CompletedAtUtc,
    DevelopmentDatabaseSeedSummary Seed);

public sealed record DevelopmentDatabaseSeedSummary(
    int Users,
    int Roles,
    int Brands,
    int Categories,
    int Products,
    int ProductVariants,
    int ProductImages,
    int SellerOffers);
