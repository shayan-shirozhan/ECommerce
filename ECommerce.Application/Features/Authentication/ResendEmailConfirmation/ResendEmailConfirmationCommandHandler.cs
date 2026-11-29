using ECommerce.Application.Abstractions.Email;
using MediatR;

namespace ECommerce.Application.Features.Authentication.ResendEmailConfirmation;

public sealed class ResendEmailConfirmationCommandHandler(
    IEmailConfirmationEmailService emailConfirmationEmailService)
    : IRequestHandler<ResendEmailConfirmationCommand, ResendEmailConfirmationResponse>
{
    public const string GenericMessage =
        "If an account exists and still needs confirmation, confirmation instructions will be sent.";

    public async Task<ResendEmailConfirmationResponse> Handle(
        ResendEmailConfirmationCommand command,
        CancellationToken cancellationToken)
    {
        await emailConfirmationEmailService.SendAsync(command.Email.Trim(), cancellationToken);
        return new ResendEmailConfirmationResponse(GenericMessage);
    }
}
