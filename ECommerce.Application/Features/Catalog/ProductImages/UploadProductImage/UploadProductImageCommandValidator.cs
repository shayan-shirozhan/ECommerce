using FluentValidation;

namespace ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;

public sealed class UploadProductImageCommandValidator : AbstractValidator<UploadProductImageCommand>
{
    public UploadProductImageCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.ProductVariantId)
            .Must(productVariantId => !productVariantId.HasValue || productVariantId.Value != Guid.Empty)
            .WithMessage("Product variant ID must not be empty when provided.");
        RuleFor(x => x.Content).Cascade(CascadeMode.Stop).NotNull().Must(content => content.CanRead)
            .WithMessage("A readable image file is required.");
        RuleFor(x => x.ContentLength)
            .GreaterThan(0)
            .LessThanOrEqualTo(ProductImageUploadLimits.MaxFileSizeBytes)
            .WithMessage($"Image file must be between 1 byte and {ProductImageUploadLimits.MaxFileSizeBytes} bytes.");
        RuleFor(x => x.AltText).MaximumLength(250);
        RuleFor(x => x.SortOrder).GreaterThanOrEqualTo(0);
    }
}
