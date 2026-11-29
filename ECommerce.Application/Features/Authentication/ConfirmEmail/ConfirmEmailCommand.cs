using MediatR;

namespace ECommerce.Application.Features.Authentication.ConfirmEmail;

public sealed record ConfirmEmailCommand(string Email, string Token) : IRequest;
