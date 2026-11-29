namespace ECommerce.Infrastructure.Storage;

public sealed class LocalFileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string RootPath { get; set; } = "App_Data/product-images";
    public string RequestPath { get; set; } = "/uploads/product-images";

    public static bool IsValid(LocalFileStorageOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.RootPath) || options.RootPath.IndexOf('\0') >= 0)
            return false;

        var requestPath = options.RequestPath;
        if (string.IsNullOrWhiteSpace(requestPath) ||
            requestPath.Length < 2 ||
            requestPath[0] != '/' ||
            requestPath.EndsWith("/", StringComparison.Ordinal) ||
            requestPath.Contains('\\') ||
            requestPath.Contains('?') ||
            requestPath.Contains('#'))
        {
            return false;
        }

        return requestPath
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .All(segment => segment is not ("." or ".."));
    }
}
