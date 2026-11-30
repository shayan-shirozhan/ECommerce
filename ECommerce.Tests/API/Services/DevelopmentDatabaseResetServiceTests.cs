using ECommerce.API.Options;
using ECommerce.API.Services;
using ECommerce.Infrastructure.Identity;
using ECommerce.Infrastructure.Persistence;
using ECommerce.Infrastructure.Persistence.Seed;
using ECommerce.Tests.Infrastructure.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ECommerce.Tests.API.Services;

public sealed class DevelopmentDatabaseResetServiceTests : PostgresTestBase
{
    [Test]
    public async Task ResetAsync_should_refuse_a_database_name_that_is_not_explicitly_allowed()
    {
        var services = new ServiceCollection();
        await using var provider = services.BuildServiceProvider();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:ECommerceDb"] = ConnectionString
            })
            .Build();
        var options = Options.Create(new DevelopmentDatabaseResetOptions
        {
            Enabled = true,
            Secret = new string('s', DevelopmentDatabaseResetOptions.MinimumSecretLength),
            ExpectedDatabaseName = "not-the-current-database",
            AdminDatabaseName = "postgres",
            OperationTimeoutSeconds = 300
        });
        var resetService = new DevelopmentDatabaseResetService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            configuration,
            options,
            NullLogger<DevelopmentDatabaseResetService>.Instance);

        var destructiveResetStarted = false;
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await resetService.ResetAsync(
                Guid.NewGuid(),
                CancellationToken.None,
                () => destructiveResetStarted = true);
        });
        Assert.That(destructiveResetStarted, Is.False);
    }

    [Test]
    public async Task ResetAsync_should_drop_database_apply_migrations_and_seed_development_data()
    {
        var databaseName = $"ecommerce_reset_{Guid.NewGuid():N}";
        var targetConnection = new NpgsqlConnectionStringBuilder(ConnectionString)
        {
            Database = databaseName,
            Pooling = false
        };

        await CreateDatabaseAsync(databaseName);

        try
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection();
            services.AddDbContext<ECommerceDbContext>(options =>
                options.UseNpgsql(targetConnection.ConnectionString));
            services.AddIdentityCore<ApplicationUser>()
                .AddRoles<IdentityRole<Guid>>()
                .AddEntityFrameworkStores<ECommerceDbContext>()
                .AddDefaultTokenProviders();

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:ECommerceDb"] = targetConnection.ConnectionString
                })
                .Build();

            await using (var provider = services.BuildServiceProvider())
            {
                await using (var initialScope = provider.CreateAsyncScope())
                {
                    var dbContext = initialScope.ServiceProvider.GetRequiredService<ECommerceDbContext>();
                    await dbContext.Database.ExecuteSqlRawAsync(
                        "CREATE TABLE reset_marker (id integer PRIMARY KEY);");
                }

                // Keep a non-pooled PostgreSQL session open to prove the reset service
                // terminates external connections before dropping the database.
                var activeConnectionString = new NpgsqlConnectionStringBuilder(targetConnection.ConnectionString)
                {
                    Pooling = false
                };
                await using var activeExternalConnection = new NpgsqlConnection(activeConnectionString.ConnectionString);
                await activeExternalConnection.OpenAsync();
                await using (var pingCommand = new NpgsqlCommand("SELECT 1;", activeExternalConnection))
                    await pingCommand.ExecuteScalarAsync();

                var options = Options.Create(new DevelopmentDatabaseResetOptions
                {
                    Enabled = true,
                    Secret = new string('r', DevelopmentDatabaseResetOptions.MinimumSecretLength),
                    ExpectedDatabaseName = databaseName,
                    AdminDatabaseName = "postgres",
                    OperationTimeoutSeconds = 300
                });
                var resetService = new DevelopmentDatabaseResetService(
                    provider.GetRequiredService<IServiceScopeFactory>(),
                    configuration,
                    options,
                    NullLogger<DevelopmentDatabaseResetService>.Instance);

                var destructiveResetStarted = false;
                var result = await resetService.ResetAsync(
                    Guid.NewGuid(),
                    CancellationToken.None,
                    () => destructiveResetStarted = true);

                Assert.Multiple(() =>
                {
                    Assert.That(destructiveResetStarted, Is.True);
                    Assert.That(result.Status, Is.EqualTo("completed"));
                    Assert.That(result.Database, Is.EqualTo(databaseName));
                    Assert.That(result.DatabaseDeleted, Is.True);
                    Assert.That(result.AppliedMigrationCount, Is.GreaterThan(0));
                    Assert.That(result.Seed.Users, Is.EqualTo(4));
                    Assert.That(result.Seed.Roles, Is.EqualTo(3));
                    Assert.That(result.Seed.Brands, Is.EqualTo(5));
                    Assert.That(result.Seed.Categories, Is.EqualTo(8));
                    Assert.That(result.Seed.Products, Is.EqualTo(6));
                    Assert.That(result.Seed.ProductVariants, Is.EqualTo(12));
                    Assert.That(result.Seed.ProductImages, Is.EqualTo(18));
                    Assert.That(result.Seed.SellerOffers, Is.EqualTo(18));
                    Assert.That(result.CompletedAtUtc, Is.GreaterThanOrEqualTo(result.StartedAtUtc));
                });

                await using var verificationScope = provider.CreateAsyncScope();
                var verificationDbContext = verificationScope.ServiceProvider.GetRequiredService<ECommerceDbContext>();
                var markerCount = await ReadResetMarkerCountAsync(verificationDbContext);
                var pendingMigrations = await verificationDbContext.Database.GetPendingMigrationsAsync();

                Assert.Multiple(() =>
                {
                    Assert.That(markerCount, Is.Zero);
                    Assert.That(pendingMigrations, Is.Empty);
                });

                var userManager = verificationScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                Assert.That(await userManager.FindByEmailAsync("admin@test.com"), Is.Not.Null);
                Assert.That(await userManager.FindByEmailAsync("seller@test.com"), Is.Not.Null);
                Assert.That(await userManager.FindByEmailAsync("seller2@test.com"), Is.Not.Null);
                Assert.That(await userManager.FindByEmailAsync("customer@test.com"), Is.Not.Null);
            }
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await DropDatabaseAsync(databaseName);
        }
    }

    private async Task CreateDatabaseAsync(string databaseName)
    {
        var adminBuilder = new NpgsqlConnectionStringBuilder(ConnectionString)
        {
            Database = "postgres",
            Pooling = false
        };

        await using var connection = new NpgsqlConnection(adminBuilder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\";", connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task DropDatabaseAsync(string databaseName)
    {
        var adminBuilder = new NpgsqlConnectionStringBuilder(ConnectionString)
        {
            Database = "postgres",
            Pooling = false
        };

        await using var connection = new NpgsqlConnection(adminBuilder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE);",
            connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<int> ReadResetMarkerCountAsync(ECommerceDbContext dbContext)
    {
        await dbContext.Database.OpenConnectionAsync();
        try
        {
            await using var command = dbContext.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE table_name = 'reset_marker';";
            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }
    }
}
