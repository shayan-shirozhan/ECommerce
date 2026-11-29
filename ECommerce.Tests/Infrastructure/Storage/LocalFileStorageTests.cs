using ECommerce.Application.Exceptions;
using ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;
using ECommerce.Infrastructure.Storage;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ECommerce.Tests.Infrastructure.Storage;

public sealed class LocalFileStorageTests
{
    private string _testRootPath = null!;
    private string _rootPath = null!;

    [SetUp]
    public void SetUp()
    {
        _testRootPath = Path.Combine(Path.GetTempPath(), "ecommerce-file-storage-tests", Guid.NewGuid().ToString("N"));
        _rootPath = Path.Combine(_testRootPath, "uploads");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_testRootPath))
            Directory.Delete(_testRootPath, recursive: true);
    }

    [Test]
    public async Task SaveProductImageAsync_should_detect_png_signature_and_generate_a_safe_name()
    {
        await AssertStoredImageAsync(
            [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13],
            ".png");
    }

    [Test]
    public async Task SaveProductImageAsync_should_detect_jpeg_signature()
    {
        await AssertStoredImageAsync(
            [255, 216, 255, 224, 0, 16, 74, 70, 73, 70, 0, 1],
            ".jpg");
    }

    [Test]
    public async Task SaveProductImageAsync_should_detect_webp_signature()
    {
        await AssertStoredImageAsync(
            [82, 73, 70, 70, 4, 0, 0, 0, 87, 69, 66, 80],
            ".webp");
    }

    [Test]
    public void SaveProductImageAsync_should_reject_an_unsupported_file_signature()
    {
        var storage = CreateStorage();

        Assert.ThrowsAsync<FileValidationException>(async () =>
            await storage.SaveProductImageAsync(new MemoryStream("not an image"u8.ToArray())));

        Assert.That(Directory.Exists(_rootPath), Is.True);
        Assert.That(Directory.GetFiles(_rootPath), Is.Empty);
    }

    [Test]
    public void SaveProductImageAsync_should_reject_files_larger_than_five_megabytes()
    {
        var storage = CreateStorage();
        var bytes = new byte[(int)ProductImageUploadLimits.MaxFileSizeBytes + 1];
        new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13 }.CopyTo(bytes, 0);

        Assert.ThrowsAsync<FileValidationException>(async () =>
            await storage.SaveProductImageAsync(new MemoryStream(bytes)));

        Assert.That(Directory.GetFiles(_rootPath), Is.Empty);
    }

    [Test]
    public async Task DeleteProductImageAsync_should_remove_a_managed_upload_but_ignore_external_urls()
    {
        var storage = CreateStorage();
        var url = await storage.SaveProductImageAsync(new MemoryStream(
            new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13 }));
        var filePath = Path.Combine(_rootPath, Path.GetFileName(url));

        await storage.DeleteProductImageAsync("https://cdn.example.test/external.jpg");
        Assert.That(File.Exists(filePath), Is.True);

        await storage.DeleteProductImageAsync(url);
        Assert.That(File.Exists(filePath), Is.False);
    }

    [Test]
    public async Task DeleteProductImageAsync_should_not_allow_path_traversal()
    {
        var storage = CreateStorage();
        Directory.CreateDirectory(_rootPath);
        var outsidePath = Path.Combine(_testRootPath, "keep.png");
        await File.WriteAllBytesAsync(outsidePath, [1, 2, 3]);

        try
        {
            await storage.DeleteProductImageAsync("/uploads/product-images/../keep.png");
            Assert.That(File.Exists(outsidePath), Is.True);
        }
        finally
        {
            File.Delete(outsidePath);
        }
    }

    private async Task AssertStoredImageAsync(byte[] bytes, string expectedExtension)
    {
        var storage = CreateStorage();
        var url = await storage.SaveProductImageAsync(new MemoryStream(bytes));
        var fileName = Path.GetFileName(url);

        Assert.Multiple(() =>
        {
            Assert.That(url, Does.StartWith("/uploads/product-images/"));
            Assert.That(Path.GetExtension(url), Is.EqualTo(expectedExtension));
            Assert.That(Guid.TryParseExact(Path.GetFileNameWithoutExtension(fileName), "N", out _), Is.True);
        });
        Assert.That(File.ReadAllBytes(Path.Combine(_rootPath, fileName)), Is.EqualTo(bytes));
    }

    private LocalFileStorage CreateStorage()
    {
        var options = Options.Create(new LocalFileStorageOptions
        {
            RootPath = _rootPath,
            RequestPath = "/uploads/product-images"
        });
        var environment = new TestHostEnvironment(_rootPath);
        return new LocalFileStorage(options, environment, NullLogger<LocalFileStorage>.Instance);
    }

    private sealed class TestHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "ECommerce.Tests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
