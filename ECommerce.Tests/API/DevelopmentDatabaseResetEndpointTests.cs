using System.Net;
using System.Text;
using System.Text.Json;
using ECommerce.API.Services;
using ECommerce.Infrastructure.Persistence;
using ECommerce.Tests.API.Fixtures;
using ECommerce.Tests.Infrastructure.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Tests.API;

public sealed class DevelopmentDatabaseResetEndpointTests : PostgresTestBase
{
    private const string ResetSecret = "development-reset-integration-test-secret";

    [Test]
    public async Task Reset_endpoint_should_not_be_mapped_when_feature_flag_is_disabled()
    {
        using var factory = CreateFactory(enableReset: false);
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(
            DevelopmentDatabaseResetEndpoint.Route,
            new StringContent("{}", Encoding.UTF8, "application/json"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public void Enabling_database_reset_outside_development_should_prevent_host_startup()
    {
        using var factory = new ECommerceApiFactory(
            ConnectionString,
            new FakeZarinPalPaymentGateway(),
            new CapturingEmailSender(),
            enableDevelopmentDatabaseReset: true,
            developmentDatabaseResetSecret: ResetSecret,
            environment: "Production");

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.That(exception!.ToString(), Does.Contain("can only be enabled when ASPNETCORE_ENVIRONMENT=Development"));
    }

    [Test]
    public async Task Reset_endpoint_should_require_secret_and_rebuild_the_development_seed()
    {
        using var factory = CreateFactory(enableReset: true);
        using var client = factory.CreateClient();

        using (var unauthorizedResponse = await client.PostAsync(
                   DevelopmentDatabaseResetEndpoint.Route,
                   new StringContent("{}", Encoding.UTF8, "application/json")))
        {
            Assert.That(unauthorizedResponse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        await using (var markerScope = factory.Services.CreateAsyncScope())
        {
            var markerDbContext = markerScope.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await markerDbContext.Database.ExecuteSqlRawAsync(
                "CREATE TABLE api_reset_marker (id integer PRIMARY KEY);");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, DevelopmentDatabaseResetEndpoint.Route)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json")
        };
        request.Headers.Add(DevelopmentDatabaseResetEndpoint.SecretHeaderName, ResetSecret);

        using var response = await client.SendAsync(request);
        var responseBody = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), responseBody);

        using var json = JsonDocument.Parse(responseBody);
        var root = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("status").GetString(), Is.EqualTo("completed"));
            Assert.That(root.GetProperty("databaseDeleted").GetBoolean(), Is.True);
            Assert.That(root.GetProperty("appliedMigrationCount").GetInt32(), Is.GreaterThan(0));
            Assert.That(root.GetProperty("seed").GetProperty("users").GetInt32(), Is.EqualTo(4));
            Assert.That(root.GetProperty("seed").GetProperty("products").GetInt32(), Is.EqualTo(6));
            Assert.That(root.GetProperty("seed").GetProperty("sellerOffers").GetInt32(), Is.EqualTo(18));
        });

        await using var verificationScope = factory.Services.CreateAsyncScope();
        var verificationDbContext = verificationScope.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        var markerCount = await verificationDbContext.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS \"Value\" FROM information_schema.tables WHERE table_name = 'api_reset_marker'")
            .SingleAsync();
        var pendingMigrations = await verificationDbContext.Database.GetPendingMigrationsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(markerCount, Is.Zero);
            Assert.That(pendingMigrations, Is.Empty);
        });
    }

    private ECommerceApiFactory CreateFactory(bool enableReset)
        => new(
            ConnectionString,
            new FakeZarinPalPaymentGateway(),
            new CapturingEmailSender(),
            enableReset,
            enableReset ? ResetSecret : null);
}
