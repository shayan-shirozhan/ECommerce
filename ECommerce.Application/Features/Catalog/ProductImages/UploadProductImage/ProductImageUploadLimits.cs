namespace ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;

public static class ProductImageUploadLimits
{
    public const long MaxFileSizeBytes = 5L * 1024 * 1024;
    public const long MaxRequestBodyBytes = MaxFileSizeBytes + 64 * 1024;
}
