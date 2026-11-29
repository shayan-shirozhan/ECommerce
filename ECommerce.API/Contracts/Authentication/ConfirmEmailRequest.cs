namespace ECommerce.API.Contracts.Authentication;

public sealed record ConfirmEmailRequest(string Email, string Token);
