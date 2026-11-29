using ECommerce.Application.Abstractions.Identity;
using MediatR;

namespace ECommerce.Application.Features.Authentication.ConfirmEmail;

public sealed class ConfirmEmailCommandHandler(IIdentityService identityService)
    : IRequestHandler<ConfirmEmailCommand>
{
    public Task Handle(ConfirmEmailCommand command, CancellationToken cancellationToken)
        => identityService.ConfirmEmailAsync(command.Email.Trim(), command.Token, cancellationToken);
}
