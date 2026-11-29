namespace ECommerce.Application.Abstractions.Email;

public interface IEmailConfirmationEmailService
{
    Task SendAsync(string email, CancellationToken cancellationToken = default);
}
