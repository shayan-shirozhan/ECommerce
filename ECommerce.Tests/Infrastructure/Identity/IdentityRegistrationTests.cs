using ECommerce.Application.Abstractions.Identity;
using ECommerce.Application.Exceptions;
using ECommerce.Infrastructure;
using ECommerce.Infrastructure.Identity;
using ECommerce.Infrastructure.Persistence;
using ECommerce.Infrastructure.Persistence.Seed;
using ECommerce.Tests.Infrastructure.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace ECommerce.Tests.Infrastructure.Identity;

public sealed class IdentityRegistrationTests : PostgresTestBase
{
    [Test]
    public async Task CreateUser_should_persist_user_and_allow_customer_role_assignment()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        await DatabaseSeeder.SeedRolesAsync(roleManager);

        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var roleService = scope.ServiceProvider.GetRequiredService<IUserRoleService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"customer-{Guid.NewGuid():N}@test.com";

        var created = await identityService.CreateUserAsync(
            email,
            "Password123!",
            "Test",
            "Customer",
            CancellationToken.None);

        await roleService.AddToRoleAsync(created.Id, ApplicationRoles.Customer);

        var persisted = await userManager.FindByIdAsync(created.Id.ToString());
        var roles = persisted is null
            ? Array.Empty<string>()
            : (await userManager.GetRolesAsync(persisted)).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(persisted, Is.Not.Null);
            Assert.That(persisted!.Email, Is.EqualTo(email));
            Assert.That(persisted!.UserName, Is.EqualTo(email));
            Assert.That(persisted!.FirstName, Is.EqualTo("Test"));
            Assert.That(persisted!.LastName, Is.EqualTo("Customer"));
            Assert.That(persisted!.EmailConfirmed, Is.False);
            Assert.That(roles, Does.Contain(ApplicationRoles.Customer));
        });

        Assert.That(await userManager.CheckPasswordAsync(persisted!, "Password123!"), Is.True);
    }

    [Test]
    public async Task Email_confirmation_should_require_its_own_token_and_allow_login_only_after_confirmation()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"email-confirm-{Guid.NewGuid():N}@test.com";

        var created = await identityService.CreateUserAsync(
            email,
            "Password123!",
            "Test",
            "Confirm",
            CancellationToken.None);

        var blockedLogin = Assert.ThrowsAsync<ForbiddenException>(async () =>
            await identityService.AuthenticateAsync(email, "Password123!", CancellationToken.None));
        Assert.That(blockedLogin!.Message, Does.Contain("confirmed"));

        var resetToken = await identityService.GeneratePasswordResetTokenAsync(email, CancellationToken.None);
        Assert.ThrowsAsync<FluentValidation.ValidationException>(async () =>
            await identityService.ConfirmEmailAsync(email, resetToken!, CancellationToken.None));

        var confirmationToken = await identityService.GenerateEmailConfirmationTokenAsync(email, CancellationToken.None);
        Assert.That(confirmationToken, Is.Not.Null.And.Not.Empty);
        Assert.ThrowsAsync<FluentValidation.ValidationException>(async () =>
            await identityService.ResetPasswordAsync(
                email,
                confirmationToken!,
                "NewPassword123!",
                CancellationToken.None));
        await identityService.ConfirmEmailAsync(email, confirmationToken!, CancellationToken.None);

        var persisted = await userManager.FindByIdAsync(created.Id.ToString());
        var authenticated = await identityService.AuthenticateAsync(email, "Password123!", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(persisted!.EmailConfirmed, Is.True);
            Assert.That(authenticated, Is.Not.Null);
            Assert.That(authenticated!.Id, Is.EqualTo(created.Id));
        });
    }

    [Test]
    public async Task ConfirmEmail_should_reject_an_invalid_or_expired_token_without_confirming_the_user()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"email-invalid-token-{Guid.NewGuid():N}@test.com";
        var created = await identityService.CreateUserAsync(email, "Password123!", "Test", "User");

        var exception = Assert.ThrowsAsync<FluentValidation.ValidationException>(async () =>
            await identityService.ConfirmEmailAsync(email, "not-a-valid-token", CancellationToken.None));
        var persisted = await userManager.FindByIdAsync(created.Id.ToString());

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Does.Contain("invalid or expired"));
            Assert.That(persisted!.EmailConfirmed, Is.False);
        });
    }

    [Test]
    public async Task CreateUser_should_reject_duplicate_email_case_insensitively()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var email = $"duplicate-{Guid.NewGuid():N}@test.com";

        await identityService.CreateUserAsync(
            email,
            "Password123!",
            "First",
            "User",
            CancellationToken.None);

        var exception = Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await identityService.CreateUserAsync(
                email.ToUpperInvariant(),
                "Password123!",
                "Second",
                "User",
                CancellationToken.None));

        Assert.That(exception!.Message, Does.Contain("already exists"));
    }

    [Test]
    public async Task DeleteUser_should_remove_created_user()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var created = await identityService.CreateUserAsync(
            $"delete-{Guid.NewGuid():N}@test.com",
            "Password123!",
            "Test",
            "Delete",
            CancellationToken.None);

        await identityService.DeleteUserAsync(created.Id, CancellationToken.None);

        Assert.That(await userManager.FindByIdAsync(created.Id.ToString()), Is.Null);
    }


    [Test]
    public async Task Authenticate_should_increment_failed_access_count_for_invalid_password()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"lockout-count-{Guid.NewGuid():N}@test.com";

        var created = await identityService.CreateUserAsync(
            email,
            "Password123!",
            "Test",
            "Login",
            CancellationToken.None);

        var result = await identityService.AuthenticateAsync(
            email,
            "WrongPassword123!",
            CancellationToken.None);

        var persisted = await userManager.FindByIdAsync(created.Id.ToString());

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Null);
            Assert.That(persisted, Is.Not.Null);
            Assert.That(persisted!.AccessFailedCount, Is.EqualTo(1));
            Assert.That(persisted.LockoutEnd, Is.Null);
        });
    }

    [Test]
    public async Task Authenticate_should_lock_account_after_maximum_failed_attempts()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"lockout-threshold-{Guid.NewGuid():N}@test.com";

        var created = await identityService.CreateUserAsync(
            email,
            "Password123!",
            "Test",
            "Lockout",
            CancellationToken.None);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var result = await identityService.AuthenticateAsync(
                email,
                "WrongPassword123!",
                CancellationToken.None);

            Assert.That(result, Is.Null);
        }

        var persisted = await userManager.FindByIdAsync(created.Id.ToString());

        Assert.Multiple(() =>
        {
            Assert.That(persisted, Is.Not.Null);
            // ASP.NET Core Identity resets the counter when the threshold triggers lockout.
            Assert.That(persisted!.AccessFailedCount, Is.Zero);
            Assert.That(persisted!.LockoutEnd, Is.Not.Null);
        });
        Assert.That(await userManager.IsLockedOutAsync(persisted!), Is.True);

        var correctPasswordResult = await identityService.AuthenticateAsync(
            email,
            "Password123!",
            CancellationToken.None);

        Assert.That(correctPasswordResult, Is.Null);
    }

    [Test]
    public async Task Authenticate_should_reset_failed_attempt_count_after_successful_login()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"lockout-reset-{Guid.NewGuid():N}@test.com";

        var created = await identityService.CreateUserAsync(
            email,
            "Password123!",
            "Test",
            "Reset",
            CancellationToken.None);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await identityService.AuthenticateAsync(
                email,
                "WrongPassword123!",
                CancellationToken.None);
        }

        var confirmationToken = await identityService.GenerateEmailConfirmationTokenAsync(email);
        await identityService.ConfirmEmailAsync(email, confirmationToken!);

        var authenticated = await identityService.AuthenticateAsync(
            email,
            "Password123!",
            CancellationToken.None);
        var persisted = await userManager.FindByIdAsync(created.Id.ToString());

        Assert.Multiple(() =>
        {
            Assert.That(authenticated, Is.Not.Null);
            Assert.That(authenticated!.Id, Is.EqualTo(created.Id));
            Assert.That(persisted, Is.Not.Null);
            Assert.That(persisted!.AccessFailedCount, Is.Zero);
            Assert.That(persisted.LockoutEnd, Is.Null);
        });
    }

    [Test]
    public async Task Initial_admin_bootstrap_should_create_only_one_admin_and_never_promote_an_existing_account()
    {
        using var provider = CreateIdentityServiceProvider();
        using var scope = provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityService>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var existingAccountEmail = $"existing-account-{Guid.NewGuid():N}@test.com";
        var firstAdminEmail = $"first-admin-{Guid.NewGuid():N}@test.com";

        await identityService.CreateUserAsync(
            existingAccountEmail,
            "Password123!",
            "Existing",
            "Customer",
            CancellationToken.None);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["BootstrapAdmin:Email"] = existingAccountEmail,
                ["BootstrapAdmin:Password"] = "AdminPassword123!",
                ["BootstrapAdmin:FirstName"] = "Initial",
                ["BootstrapAdmin:LastName"] = "Administrator"
            })
            .Build();

        var existingAccountAttempt = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await InitialAdminBootstrapper.CreateAsync(
                dbContext,
                userManager,
                roleManager,
                configuration,
                CancellationToken.None));

        Assert.That(existingAccountAttempt!.Message, Does.Contain("already belongs"));

        var existingUser = await userManager.FindByEmailAsync(existingAccountEmail);
        Assert.That(existingUser, Is.Not.Null);
        Assert.That(await userManager.IsInRoleAsync(existingUser!, ApplicationRoles.Admin), Is.False);

        configuration["BootstrapAdmin:Email"] = firstAdminEmail;

        await InitialAdminBootstrapper.CreateAsync(
            dbContext,
            userManager,
            roleManager,
            configuration,
            CancellationToken.None);

        var admin = await userManager.FindByEmailAsync(firstAdminEmail);
        Assert.That(admin, Is.Not.Null);
        Assert.That(await userManager.CheckPasswordAsync(admin!, "AdminPassword123!"), Is.True);
        Assert.That(await userManager.IsInRoleAsync(admin!, ApplicationRoles.Admin), Is.True);
        Assert.That(admin!.EmailConfirmed, Is.True);

        var secondAttempt = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await InitialAdminBootstrapper.CreateAsync(
                dbContext,
                userManager,
                roleManager,
                configuration,
                CancellationToken.None));

        Assert.That(secondAttempt!.Message, Does.Contain("already exists"));
        Assert.That((await userManager.GetUsersInRoleAsync(ApplicationRoles.Admin)), Has.Count.EqualTo(1));
    }

    private ServiceProvider CreateIdentityServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:ECommerceDb"] = ConnectionString,
                ["Jwt:Issuer"] = "ECommerce.Tests",
                ["Jwt:Audience"] = "ECommerce.Tests",
                ["Jwt:SecretKey"] = new string('S', 64)
            })
            .Build();

        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider();
    }
}
