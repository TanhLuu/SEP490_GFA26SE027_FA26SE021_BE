using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Microsoft.Extensions.Hosting;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Infrastructure.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Infrastructure.EmailDelivery;

namespace BizConnect.Notification.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        //if (connection.Database != "notification_db" || connection.Username != "notification_user")
        //    throw new InvalidOperationException("Notification requires its own notification_db/notification_user connection.");
        services.AddDbContext<NotificationDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(sp => new SafeTemplateRenderer(sp.GetRequiredService<IHostEnvironment>().IsDevelopment()
            && configuration.GetValue<bool>("InternalEmail:AllowDevelopmentLoopbackActionUrls")));
        services.AddSingleton<ICredentialKeySource, ExternalCredentialKeys>();
        services.AddSingleton<ICredentialCipher, CredentialCipher>();
        services.AddScoped<INotificationAdministration, NotificationAdministration>();
        services.AddSingleton<ISmtpSessionFactory, MailKitSessionFactory>();
        services.AddScoped<IEmailTransport, MailKitEmailTransport>();
        services.AddScoped<IEmailDeliveryStore, PostgresEmailDeliveryStore>();
        services.AddScoped<Application.InApp.IInAppNotificationStore, InApp.PostgresInAppNotificationStore>();
        services.AddScoped<NotificationSeedService>();
        services.AddHostedService<NotificationSeedStartup>();
        services.AddHealthChecks().AddCheck<NotificationReadinessCheck>("notification_database", tags: ["ready"]);
        return services;
    }
}
