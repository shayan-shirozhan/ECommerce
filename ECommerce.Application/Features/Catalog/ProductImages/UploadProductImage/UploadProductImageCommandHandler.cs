using ECommerce.Application.Abstractions.Persistence;
using ECommerce.Application.Abstractions.Storage;
using ECommerce.Application.Exceptions;
using ECommerce.Domain.Entities;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;

public sealed class UploadProductImageCommandHandler(
    IProductRepository productRepository,
    IProductVariantRepository productVariantRepository,
    IProductImageRepository productImageRepository,
    IFileStorage fileStorage,
    IUnitOfWork unitOfWork,
    ILogger<UploadProductImageCommandHandler> logger) : IRequestHandler<UploadProductImageCommand, Guid>
{
    public async Task<Guid> Handle(UploadProductImageCommand command, CancellationToken cancellationToken)
    {
        var productExists = await productRepository.ExistsAsync(command.ProductId, cancellationToken);
        if (!productExists)
            throw new NotFoundException($"Product with id '{command.ProductId}' was not found.");

        if (command.ProductVariantId is Guid productVariantId)
        {
            var variant = await productVariantRepository.GetByIdWithDetailsAsync(
                productVariantId,
                cancellationToken);

            if (variant is null)
                throw new NotFoundException($"Product variant with id '{productVariantId}' was not found.");

            if (variant.ProductId != command.ProductId)
                throw new BusinessRuleException("Product variant must belong to the specified product.");
        }

        var imageUrl = await fileStorage.SaveProductImageAsync(command.Content, cancellationToken);

        try
        {
            var productImage = ProductImage.Create(
                command.ProductId,
                imageUrl,
                command.AltText,
                command.SortOrder,
                command.IsPrimary,
                command.ProductVariantId);

            await productImageRepository.AddAsync(productImage, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return productImage.Id;
        }
        catch
        {
            // The database and filesystem cannot participate in one transaction. Compensate
            // for a failed database write so an unreferenced upload is not left behind.
            try
            {
                await fileStorage.DeleteProductImageAsync(imageUrl, CancellationToken.None);
            }
            catch (Exception cleanupException)
            {
                logger.LogError(
                    cleanupException,
                    "Could not remove product image file {ImageUrl} after its database write failed.",
                    imageUrl);
            }

            throw;
        }
    }
}
