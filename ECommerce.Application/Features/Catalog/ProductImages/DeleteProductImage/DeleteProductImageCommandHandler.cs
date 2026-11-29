using ECommerce.Application.Abstractions.Persistence;
using ECommerce.Application.Abstractions.Storage;
using ECommerce.Application.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Features.Catalog.ProductImages.DeleteProductImage;

public sealed class DeleteProductImageCommandHandler(
    IProductImageRepository productImageRepository,
    IFileStorage fileStorage,
    IUnitOfWork unitOfWork,
    ILogger<DeleteProductImageCommandHandler> logger) : IRequestHandler<DeleteProductImageCommand>
{
    public async Task Handle(
        DeleteProductImageCommand command,
        CancellationToken cancellationToken)
    {
        var productImage = await productImageRepository.GetByIdForUpdateAsync(
            command.ProductImageId,
            cancellationToken);

        if (productImage is null)
            throw new NotFoundException(
                $"Product image with id '{command.ProductImageId}' was not found.");

        var imageUrl = productImage.Url;
        productImageRepository.Remove(productImage);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            // External URLs are ignored by the storage provider. Local uploads are removed only
            // after the database record is deleted, so a failed database write cannot break the URL.
            await fileStorage.DeleteProductImageAsync(imageUrl, CancellationToken.None);
        }
        catch (Exception exception)
        {
            // The database has already committed. Report success and leave an actionable log
            // rather than returning an error that cannot be retried through this endpoint.
            logger.LogError(
                exception,
                "Product image record {ProductImageId} was deleted, but file cleanup failed for {ImageUrl}.",
                command.ProductImageId,
                imageUrl);
        }
    }
}
