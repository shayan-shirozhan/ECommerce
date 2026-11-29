namespace ECommerce.Application.Abstractions.Storage;

/// <summary>
/// Stores and removes public product image files. The returned URL is relative to the API host.
/// Implementations must not trust a client-supplied file name or content type.
/// </summary>
public interface IFileStorage
{
    Task<string> SaveProductImageAsync(Stream content, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an image previously created by this storage provider. External URLs are ignored.
    /// </summary>
    Task DeleteProductImageAsync(string url, CancellationToken cancellationToken = default);
}
