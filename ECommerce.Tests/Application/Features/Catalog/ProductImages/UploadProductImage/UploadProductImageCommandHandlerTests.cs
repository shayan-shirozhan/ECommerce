using ECommerce.Application;
using ECommerce.Application.Abstractions.Persistence;
using ECommerce.Application.Abstractions.Storage;
using ECommerce.Application.Exceptions;
using ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;
using ECommerce.Domain.Entities;
using ECommerce.Infrastructure;
using ECommerce.Tests.Infrastructure.Fixtures;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Tests.Application.Features.Catalog.ProductImages.UploadProductImage;

public sealed class UploadProductImageCommandHandlerTests : PostgresTestBase
{
    [Test]
    public async Task Handle_should_store_file_and_persist_product_variant_image_metadata()
    {
        var seeded = await SeedProductAsync(includeVariant: true);
        var fileStorage = new FakeFileStorage();
        using var provider = CreateProvider(fileStorage);
        using var content = new MemoryStream(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13 });

        var imageId = await SendAsync(provider, new UploadProductImageCommand(
            seeded.ProductId,
            seeded.VariantId,
            content,
            content.Length,
            "Variant front view",
            2,
            true));

        await using var verificationContext = CreateDbContext();
        var image = await verificationContext.ProductImages.SingleAsync(candidate => candidate.Id == imageId);

        Assert.Multiple(() =>
        {
            Assert.That(fileStorage.SaveCalls, Is.EqualTo(1));
            Assert.That(image.ProductId, Is.EqualTo(seeded.ProductId));
            Assert.That(image.ProductVariantId, Is.EqualTo(seeded.VariantId));
            Assert.That(image.Url, Is.EqualTo(FakeFileStorage.StoredUrl));
            Assert.That(image.AltText, Is.EqualTo("Variant front view"));
            Assert.That(image.SortOrder, Is.EqualTo(2));
            Assert.That(image.IsPrimary, Is.True);
        });
    }

    [Test]
    public async Task Handle_should_reject_variant_owned_by_another_product_before_storing_file()
    {
        var target = await SeedProductAsync();
        var variantOwner = await SeedProductAsync(includeVariant: true);
        var fileStorage = new FakeFileStorage();
        using var provider = CreateProvider(fileStorage);
        using var content = new MemoryStream(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13 });

        var exception = Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await SendAsync(provider, new UploadProductImageCommand(
                target.ProductId,
                variantOwner.VariantId,
                content,
                content.Length,
                null,
                0,
                false)));

        await using var verificationContext = CreateDbContext();
        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Does.Contain("must belong"));
            Assert.That(fileStorage.SaveCalls, Is.Zero);
        });
        Assert.That(
            await verificationContext.ProductImages.AnyAsync(image => image.ProductId == target.ProductId),
            Is.False);
    }

    [Test]
    public async Task Handle_should_remove_uploaded_file_when_database_persistence_fails()
    {
        var seeded = await SeedProductAsync();
        var fileStorage = new FakeFileStorage();
        using var provider = CreateProvider(fileStorage, failUnitOfWork: true);
        using var content = new MemoryStream(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13 });

        var exception = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await SendAsync(provider, new UploadProductImageCommand(
                seeded.ProductId,
                null,
                content,
                content.Length,
                null,
                0,
                false)));

        await using var verificationContext = CreateDbContext();
        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Is.EqualTo("Simulated persistence failure."));
            Assert.That(fileStorage.SaveCalls, Is.EqualTo(1));
            Assert.That(fileStorage.DeletedUrls, Is.EqualTo(new[] { FakeFileStorage.StoredUrl }));
        });
        Assert.That(
            await verificationContext.ProductImages.AnyAsync(image => image.ProductId == seeded.ProductId),
            Is.False);
    }

    [Test]
    public async Task Handle_should_throw_not_found_when_product_does_not_exist_without_storing_file()
    {
        var fileStorage = new FakeFileStorage();
        using var provider = CreateProvider(fileStorage);
        using var content = new MemoryStream(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13 });

        Assert.ThrowsAsync<NotFoundException>(async () =>
            await SendAsync(provider, new UploadProductImageCommand(
                Guid.NewGuid(),
                null,
                content,
                content.Length,
                null,
                0,
                false)));

        Assert.That(fileStorage.SaveCalls, Is.Zero);
    }

    private async Task<SeededProduct> SeedProductAsync(bool includeVariant = false)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var brand = Brand.Create($"Brand-{suffix}");
        var category = Category.Create($"Category-{suffix}");
        var product = Product.Create(
            $"Product-{suffix}",
            "Product image upload ownership test",
            brand.Id,
            category.Id);

        ProductVariant? variant = null;
        if (includeVariant)
            variant = ProductVariant.Create(product.Id, $"SKU-{suffix}", "Test variant");

        await using var context = CreateDbContext();
        context.AddRange(brand, category, product);
        if (variant is not null)
            context.ProductVariants.Add(variant);
        await context.SaveChangesAsync();

        return new SeededProduct(product.Id, variant?.Id);
    }

    private ServiceProvider CreateProvider(FakeFileStorage fileStorage, bool failUnitOfWork = false)
    {
        var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ECommerceDb"] = ConnectionString;
        configuration["Jwt:Issuer"] = "ECommerce.Tests";
        configuration["Jwt:Audience"] = "ECommerce.Tests";
        configuration["Jwt:ExpirationMinutes"] = "60";
        configuration["Jwt:SecretKey"] = new string('t', 32);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(configuration);
        services.AddSingleton<IFileStorage>(fileStorage);
        if (failUnitOfWork)
            services.AddScoped<IUnitOfWork, FailingUnitOfWork>();

        return services.BuildServiceProvider();
    }

    private static async Task<Guid> SendAsync(
        IServiceProvider provider,
        UploadProductImageCommand command)
    {
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        return await sender.Send(command);
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public const string StoredUrl = "/uploads/product-images/0123456789abcdef0123456789abcdef.png";
        public int SaveCalls { get; private set; }
        public List<string> DeletedUrls { get; } = [];

        public Task<string> SaveProductImageAsync(Stream content, CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return Task.FromResult(StoredUrl);
        }

        public Task DeleteProductImageAsync(string url, CancellationToken cancellationToken = default)
        {
            DeletedUrls.Add(url);
            return Task.CompletedTask;
        }
    }

    private sealed class FailingUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<int>(new InvalidOperationException("Simulated persistence failure."));

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken = default) =>
            Task.FromException(new InvalidOperationException("Simulated persistence failure."));
    }

    private sealed record SeededProduct(Guid ProductId, Guid? VariantId);
}
