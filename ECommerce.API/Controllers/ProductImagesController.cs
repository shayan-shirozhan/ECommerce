using ECommerce.API.Contracts.Catalog;
using ECommerce.API.RateLimiting;
using ECommerce.Application.Abstractions.Identity;
using ECommerce.Application.Features.Catalog.ProductImages.CreateProductImage;
using ECommerce.Application.Features.Catalog.ProductImages.DeleteProductImage;
using ECommerce.Application.Features.Catalog.ProductImages.GetProductImageById;
using ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

[ApiController]
[Route("api/product-images")]
[Authorize(Roles = ApplicationRoles.Admin)]
public class ProductImagesController(ISender sender) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductImageDto>> GetProductImage(Guid id, CancellationToken cancellationToken)
    {
        var image = await sender.Send(new GetProductImageByIdQuery(id), cancellationToken);
        return Ok(image);
    }

    [HttpPost]
    [WriteRateLimited]
    public async Task<ActionResult> Create(CreateProductImageCommand command, CancellationToken cancellationToken)
    {
        var imageId = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetProductImage), new { Id = imageId }, new { Id = imageId });
    }

    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ProductImageUploadLimits.MaxRequestBodyBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ProductImageUploadLimits.MaxRequestBodyBytes)]
    [WriteRateLimited]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult> Upload(
        [FromForm] UploadProductImageRequest request,
        CancellationToken cancellationToken)
    {
        await using var content = request.File!.OpenReadStream();
        var imageId = await sender.Send(new UploadProductImageCommand(
            request.ProductId,
            request.ProductVariantId,
            content,
            request.File.Length,
            request.AltText,
            request.SortOrder,
            request.IsPrimary), cancellationToken);

        return CreatedAtAction(nameof(GetProductImage), new { Id = imageId }, new { Id = imageId });
    }

    [HttpDelete("{id:guid}")]
    [WriteRateLimited]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteProductImageCommand(id), cancellationToken);
        return NoContent();
    }
}
