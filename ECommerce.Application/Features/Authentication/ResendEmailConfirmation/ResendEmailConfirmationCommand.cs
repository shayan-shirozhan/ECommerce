using MediatR;

namespace ECommerce.Application.Features.Authentication.ResendEmailConfirmation;

public sealed record ResendEmailConfirmationCommand(string Email)
    : IRequest<ResendEmailConfirmationResponse>;
