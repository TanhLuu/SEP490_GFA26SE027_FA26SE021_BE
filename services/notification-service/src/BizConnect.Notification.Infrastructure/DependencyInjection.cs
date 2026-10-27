using BizConnect.Persistence;
﻿using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Microsoft.AspNetCore.DataProtection;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Infrastructure.Push;
using Microsoft.Extensions.Hosting;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Infrastructure.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Infrastructure.EmailDelivery;

namespace BizConnect.Notification.Infrastructure;

public static class NotificationTenantCutover
{
    /// <summary>Notifications, recipients and delivery attempts of an association move to its schema; notifications
    /// without an association and every platform-wide table (outbox included) stay in public.</summary>
    public static TenantCutoverModel Model()
    {
        using var db = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql().Options);
        var tables = db.Model.GetEntityTypes().Where(e => !NotificationDbContext.SharedEntities.Contains(e.ClrType))
            .Select(e => e.GetTableName()!).Distinct().ToArray();
        return new(tables, [], KeepsPlatformRows: true);
    }
}

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddIntegrationRetention<NotificationDbContext>(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        //if (connection.Database != "notification_db" || connection.Username != "notification_user")
        //    throw new InvalidOperationException("Notification requires its own notification_db/notification_user connection.");
        var storage = new TenantSchemaSettings(TenantSchemaNames.Mode(configuration));
        services.AddSingleton(storage);
        // Registry reads use their own small pool: they run while EF opens a connection and must not recurse into it.
        services.AddSingleton(sp => TenantSchemaRegistry.Create(connectionString, sp.GetService<TimeProvider>() ?? TimeProvider.System,
            "public.notification_tenant_schemas", "notification-tenant-registry"));
        services.AddSingleton<ITenantSchemaLookup>(sp => sp.GetRequiredService<TenantSchemaRegistry>());
        // Service-wide work stays on public: notifications without an association (platform e-mail) live there.
        services.AddSingleton<ITenantSearchPath>(sp => new SchemaTenantSearchPath(storage.Mode, sp.GetRequiredService<TenantSchemaRegistry>(), "public"));
        services.AddSingleton(sp => new TenantSchemaProvisioner(connectionString, sp.GetRequiredService<TenantSchemaRegistry>(),
            (connection, schema) => new NotificationAssociationDbContext(TenantSchemaProvisioner.Options<NotificationAssociationDbContext>(connection, schema)),
            "notification-tenant-schema"));
        services.AddSingleton(sp => new TenantSchemaCutover(sp.GetRequiredService<TenantSchemaRegistry>(), sp.GetRequiredService<TenantSchemaProvisioner>(),
            NotificationTenantCutover.Model()));
        services.AddSingleton<TenantWorkScopes>();
        services.AddSingleton<TenantFanOut>();
        services.AddTenantSession();
        services.AddDbContext<NotificationDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddSingleton(TimeProvider.System);
        services.Configure<FcmOptions>(configuration.GetSection(FcmOptions.Section));
        var pushKeys = services.AddDataProtection().SetApplicationName("BizConnect.Notification.Push");
        if (configuration["Push:Fcm:DataProtectionKeysPath"] is { Length: > 0 } pushKeyPath)
            pushKeys.PersistKeysToFileSystem(new DirectoryInfo(pushKeyPath));
        services.AddSingleton<PushTokenProtection>();
        services.AddScoped<IMobilePushDeviceStore, PostgresMobilePushDeviceStore>();
        services.AddSingleton<FcmCredentialProtection>();
        services.AddScoped<FcmConfigurationStore>();
        services.AddScoped<IFcmAdministration>(sp => sp.GetRequiredService<FcmConfigurationStore>());
        services.AddScoped<IFcmRuntimeConfigurationSource>(sp => sp.GetRequiredService<FcmConfigurationStore>());
        services.AddSingleton<FirebaseMobilePushTransport>();
        services.AddSingleton<IMobilePushTransport>(sp => sp.GetRequiredService<FirebaseMobilePushTransport>());
        services.AddSingleton<IFcmConnectionTester>(sp => sp.GetRequiredService<FirebaseMobilePushTransport>());
        services.AddScoped<MobilePushDispatcher>();
        services.AddHostedService<MobilePushWorker>();
        services.Replace(ServiceDescriptor.Singleton(sp => new SafeTemplateRenderer(sp.GetRequiredService<IHostEnvironment>().IsDevelopment()
            && configuration.GetValue<bool>("InternalEmail:AllowDevelopmentLoopbackActionUrls"))));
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
