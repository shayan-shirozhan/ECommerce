using ECommerce.Application.Abstractions.Email;
using ECommerce.Application.Abstractions.Identity;
using ECommerce.Application.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ECommerce.Application.Services;

public sealed class EmailConfirmationEmailService(
    IIdentityService identityService,
    IEmailSender emailSender,
    IOptions<EmailConfirmationEmailOptions> options,
    ILogger<EmailConfirmationEmailService> logger)
    : IEmailConfirmationEmailService
{
    public async Task SendAsync(string email, CancellationToken cancellationToken = default)
    {
        try
        {
            var token = await identityService.GenerateEmailConfirmationTokenAsync(email, cancellationToken);
            if (token is null)
                return;

            var settings = options.Value;
            if (string.IsNullOrWhiteSpace(settings.FrontendUrl))
            {
                logger.LogError("Email confirmation delivery was skipped because EmailConfirmationEmail:FrontendUrl is not configured.");
                return;
            }

            var separator = settings.FrontendUrl.Contains('?') ? "&" : "?";
            var confirmationLink = $"{settings.FrontendUrl}{separator}email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
            var message = new EmailMessage(
                email,
                "Confirm your ECommerce email address",
                $"Please confirm your email address by opening the following link. The link expires in {settings.TokenLifespanHours} hours.\n\n{confirmationLink}");

            await emailSender.SendAsync(message, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Account creation is durable before email delivery. A user can safely request another message.
            logger.LogError(exception, "Email confirmation delivery failed. The account can request a new confirmation email.");
        }
    }
}
