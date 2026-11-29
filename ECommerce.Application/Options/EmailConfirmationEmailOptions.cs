namespace ECommerce.Application.Options;

public sealed class EmailConfirmationEmailOptions
{
    public const string SectionName = "EmailConfirmationEmail";

    public string FrontendUrl { get; set; } = "http://localhost:5173/confirm-email";

    public int TokenLifespanHours { get; set; } = 24;
}
