using MediatR;

namespace ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;

public sealed record UploadProductImageCommand(
    Guid ProductId,
    Guid? ProductVariantId,
    Stream Content,
    long ContentLength,
    string? AltText,
    int SortOrder,
    bool IsPrimary) : IRequest<Guid>;
