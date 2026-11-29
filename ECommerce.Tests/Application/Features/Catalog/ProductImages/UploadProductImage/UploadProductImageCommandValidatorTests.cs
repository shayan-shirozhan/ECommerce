using ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;

namespace ECommerce.Tests.Application.Features.Catalog.ProductImages.UploadProductImage;

public sealed class UploadProductImageCommandValidatorTests
{
    private readonly UploadProductImageCommandValidator _validator = new();

    [Test]
    public void Validate_should_accept_valid_upload_metadata()
    {
        using var content = new MemoryStream(new byte[] { 1, 2, 3, 4 });
        var command = CreateCommand(content, content.Length);

        var result = _validator.Validate(command);

        Assert.That(result.IsValid, Is.True, result.ToString());
    }

    [TestCase(0L)]
    [TestCase(ProductImageUploadLimits.MaxFileSizeBytes + 1)]
    public void Validate_should_reject_empty_or_oversized_files(long contentLength)
    {
        using var content = new MemoryStream(new byte[] { 1, 2, 3, 4 });
        var result = _validator.Validate(CreateCommand(content, contentLength));

        Assert.That(result.Errors.Any(error => error.PropertyName == nameof(UploadProductImageCommand.ContentLength)),
            Is.True);
    }

    [Test]
    public void Validate_should_reject_negative_sort_order()
    {
        using var content = new MemoryStream(new byte[] { 1, 2, 3, 4 });
        var command = CreateCommand(content, content.Length) with { SortOrder = -1 };

        var result = _validator.Validate(command);

        Assert.That(result.Errors.Any(error => error.PropertyName == nameof(UploadProductImageCommand.SortOrder)),
            Is.True);
    }

    private static UploadProductImageCommand CreateCommand(Stream content, long contentLength) => new(
        Guid.NewGuid(),
        null,
        content,
        contentLength,
        "Product image",
        0,
        false);
}
