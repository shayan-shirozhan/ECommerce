namespace ECommerce.API.Options;

public sealed class DevelopmentDatabaseResetOptions
{
    public const string SectionName = "DevelopmentDatabaseReset";
    public const int MinimumSecretLength = 32;

    public bool Enabled { get; set; }
    public string Secret { get; set; } = string.Empty;
    public string ExpectedDatabaseName { get; set; } = string.Empty;
    public string AdminDatabaseName { get; set; } = "postgres";
    public int OperationTimeoutSeconds { get; set; } = 300;

    public bool HasValidConfiguration =>
        Enabled &&
        Secret is { Length: >= MinimumSecretLength } &&
        !string.IsNullOrWhiteSpace(Secret) &&
        !string.IsNullOrWhiteSpace(ExpectedDatabaseName) &&
        !string.Equals(ExpectedDatabaseName, "postgres", StringComparison.OrdinalIgnoreCase) &&
        !ExpectedDatabaseName.StartsWith("template", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(AdminDatabaseName) &&
        !AdminDatabaseName.StartsWith("template", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(ExpectedDatabaseName, AdminDatabaseName, StringComparison.OrdinalIgnoreCase) &&
        OperationTimeoutSeconds is >= 30 and <= 900;
}
