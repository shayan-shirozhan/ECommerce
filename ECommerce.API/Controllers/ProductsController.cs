using ECommerce.API.RateLimiting;
using ECommerce.API.Contracts.Catalog;
using ECommerce.Application.Abstractions.Identity;
using ECommerce.Application.Features.Catalog.Products.ActivateProduct;
using ECommerce.Application.Features.Catalog.Products.CreateProduct;
using ECommerce.Application.Features.Catalog.Products.DeactivateProduct;
using ECommerce.Application.Features.Catalog.Products.GetProductById;
using ECommerce.Application.Features.Catalog.Products.GetProducts;
using ECommerce.Application.Features.Catalog.Products.UpdateProduct;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.API.Controllers;

[ApiController]
[Route("api/products")]
[Authorize(Roles = ApplicationRoles.Admin)]
public class ProductsController(ISender sender) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<GetProductsResponse>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] Guid? brandId = null,
        [FromQuery] decimal? minPrice = null,
        [FromQuery] decimal? maxPrice = null,
        [FromQuery] string? search = null,
        [FromQuery] string sortBy = ProductSortOptions.Newest,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new GetProductsQuery(
                page,
                pageSize,
                categoryId,
                brandId,
                minPrice,
                maxPrice,
                search,
                sortBy),
            cancellationToken);

        return Ok(result);
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDetailsDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetProductByIdQuery(id),
            cancellationToken);

        return Ok(result);
    }

    [HttpPut("{id:guid}")]
    [WriteRateLimited]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new UpdateProductCommand(
                id,
                request.Name,
                request.Description,
                request.BrandId,
                request.CategoryId),
            cancellationToken);

        return NoContent();
    }

    [HttpPut("{id:guid}/activate")]
    [WriteRateLimited]
    public async Task<IActionResult> Activate(
        Guid id,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new ActivateProductCommand(id),
            cancellationToken);

        return NoContent();
    }

    [HttpPut("{id:guid}/deactivate")]
    [WriteRateLimited]
    public async Task<IActionResult> Deactivate(
        Guid id,
        CancellationToken cancellationToken)
    {
        await sender.Send(
            new DeactivateProductCommand(id),
            cancellationToken);

        return NoContent();
    }

    [HttpPost]
    [WriteRateLimited]
    public async Task<ActionResult> Create(
        CreateProductCommand command,
        CancellationToken cancellationToken)
    {
        var productId = await sender.Send(command, cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = productId },
            new { id = productId });
    }
}
