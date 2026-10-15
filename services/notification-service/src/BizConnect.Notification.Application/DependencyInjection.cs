using Microsoft.Extensions.DependencyInjection;
using BizConnect.Notification.Application.EmailDelivery;

namespace BizConnect.Notification.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<SafeTemplateRenderer>();
        services.AddScoped<IEmailDeliveryService, EmailDeliveryService>();
        services.AddScoped<InApp.InAppNotificationService>();
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(DependencyInjection).Assembly));
        return services;
    }
}
