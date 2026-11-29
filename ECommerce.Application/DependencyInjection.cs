using ECommerce.Application.Behaviors;
using ECommerce.Application.Features.Payments.Shared;
using ECommerce.Application.Abstractions.Email;
using ECommerce.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<ZarinPalPaymentVerifier>();
        services.AddScoped<IEmailConfirmationEmailService, EmailConfirmationEmailService>();

        return services;
    }
}
