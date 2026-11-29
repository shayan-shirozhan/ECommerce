using Microsoft.AspNetCore.Identity;

namespace ECommerce.Infrastructure.Identity;

public sealed class EmailConfirmationTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public const string ProviderName = "ECommerceEmailConfirmation";

    public EmailConfirmationTokenProviderOptions()
    {
        Name = "ECommerce.EmailConfirmationTokenProvider";
        TokenLifespan = TimeSpan.FromHours(24);
    }
}
