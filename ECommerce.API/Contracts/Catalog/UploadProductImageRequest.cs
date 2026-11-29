using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace ECommerce.API.Contracts.Catalog;

public sealed class UploadProductImageRequest
{
    public Guid ProductId { get; init; }
    public Guid? ProductVariantId { get; init; }

    [Required]
    public IFormFile? File { get; init; }

    [StringLength(250)]
    public string? AltText { get; init; }

    [Range(0, int.MaxValue)]
    public int SortOrder { get; init; }

    public bool IsPrimary { get; init; }
}
