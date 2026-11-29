using ECommerce.Application.Abstractions.Email;
using Microsoft.Extensions.Logging;

namespace ECommerce.Infrastructure.Email;

internal sealed class DisabledEmailSender(ILogger<DisabledEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogWarning(
            "Email delivery is not configured. No email was sent. Configure an SMTP IEmailSender to enable account email workflows.");
        return Task.CompletedTask;
    }
}
