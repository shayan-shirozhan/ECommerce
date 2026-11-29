using ECommerce.Application.Abstractions.Storage;
using ECommerce.Application.Exceptions;
using ECommerce.Application.Features.Catalog.ProductImages.UploadProductImage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Storage;

public sealed class LocalFileStorage(
    IOptions<LocalFileStorageOptions> options,
    IHostEnvironment environment,
    ILogger<LocalFileStorage> logger) : IFileStorage
{
    private const int ImageHeaderLength = 12;
    private const int BufferSize = 81920;

    private readonly string _rootPath = ResolveRootPath(options.Value, environment.ContentRootPath);
    private readonly string _requestPath = options.Value.RequestPath;

    public async Task<string> SaveProductImageAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!content.CanRead)
            throw new FileValidationException("The uploaded image stream is not readable.");

        Directory.CreateDirectory(_rootPath);

        var temporaryPath = Path.Combine(_rootPath, $".{Guid.NewGuid():N}.uploading");
        try
        {
            string extension;
            await using (var output = new FileStream(
                             temporaryPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             BufferSize,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var header = new byte[ImageHeaderLength];
                var headerLength = 0;

                while (headerLength < header.Length)
                {
                    var bytesRead = await content.ReadAsync(
                        header.AsMemory(headerLength, header.Length - headerLength),
                        cancellationToken);

                    if (bytesRead == 0)
                        break;

                    headerLength += bytesRead;
                }

                extension = DetectImageExtension(header.AsSpan(0, headerLength))
                    ?? throw new FileValidationException("Only JPEG, PNG, and WebP image files are supported.");

                long totalBytes = headerLength;
                if (totalBytes > ProductImageUploadLimits.MaxFileSizeBytes)
                    throw new FileValidationException("Image file exceeds the 5 MB size limit.");

                await output.WriteAsync(header.AsMemory(0, headerLength), cancellationToken);

                var buffer = new byte[BufferSize];
                while (true)
                {
                    var bytesRead = await content.ReadAsync(buffer.AsMemory(), cancellationToken);
                    if (bytesRead == 0)
                        break;

                    totalBytes += bytesRead;
                    if (totalBytes > ProductImageUploadLimits.MaxFileSizeBytes)
                        throw new FileValidationException("Image file exceeds the 5 MB size limit.");

                    await output.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                }

                await output.FlushAsync(cancellationToken);
            }

            var fileName = $"{Guid.NewGuid():N}.{extension}";
            var destinationPath = Path.Combine(_rootPath, fileName);
            File.Move(temporaryPath, destinationPath);

            return $"{_requestPath}/{fileName}";
        }
        catch
        {
            TryDeleteTemporaryFile(temporaryPath);
            throw;
        }
    }

    public Task DeleteProductImageAsync(string url, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetManagedFileName(url, out var fileName))
            return Task.CompletedTask;

        var filePath = Path.GetFullPath(Path.Combine(_rootPath, fileName));
        var rootWithSeparator = _rootPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootPath
            : _rootPath + Path.DirectorySeparatorChar;

        if (!filePath.StartsWith(rootWithSeparator, GetPathComparison()))
            return Task.CompletedTask;

        if (File.Exists(filePath))
            File.Delete(filePath);

        return Task.CompletedTask;
    }

    public static string ResolveRootPath(LocalFileStorageOptions options, string contentRootPath)
    {
        var path = Path.IsPathRooted(options.RootPath)
            ? options.RootPath
            : Path.Combine(contentRootPath, options.RootPath);

        return Path.GetFullPath(path);
    }

    private static string? DetectImageExtension(ReadOnlySpan<byte> header)
    {
        if (header.Length < ImageHeaderLength)
            return null;

        ReadOnlySpan<byte> pngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (header.Length >= pngSignature.Length && header[..pngSignature.Length].SequenceEqual(pngSignature))
            return "png";

        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return "jpg";

        if (header.Length >= ImageHeaderLength &&
            header[..4].SequenceEqual("RIFF"u8) &&
            header[8..12].SequenceEqual("WEBP"u8))
        {
            return "webp";
        }

        return null;
    }

    private bool TryGetManagedFileName(string url, out string fileName)
    {
        fileName = string.Empty;
        if (string.IsNullOrWhiteSpace(url))
            return false;

        var prefix = $"{_requestPath}/";
        if (!url.StartsWith(prefix, StringComparison.Ordinal))
            return false;

        var candidate = url[prefix.Length..];
        if (candidate.Length == 0 ||
            candidate.Contains('/') ||
            candidate.Contains('\\') ||
            candidate.Contains('?') ||
            candidate.Contains('#'))
        {
            return false;
        }

        var extension = Path.GetExtension(candidate);
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(candidate);
        if (extension is not (".jpg" or ".png" or ".webp") ||
            !Guid.TryParseExact(nameWithoutExtension, "N", out _))
        {
            return false;
        }

        fileName = candidate;
        return true;
    }

    private void TryDeleteTemporaryFile(string temporaryPath)
    {
        try
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not remove temporary product image file {TemporaryPath}.", temporaryPath);
        }
    }

    private static StringComparison GetPathComparison() =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
}
