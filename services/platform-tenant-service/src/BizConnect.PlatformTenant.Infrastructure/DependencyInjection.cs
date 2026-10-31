using BizConnect.Persistence;
using BizConnect.Storage;
using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BizConnect.PlatformTenant.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPrivateFileStorage();
        services.AddScoped(sp => new PrivateFileCutover<PlatformTenantDbContext>(sp.GetRequiredService<PlatformTenantDbContext>(), sp.GetRequiredService<IPrivateFileStorage>(), new[] { new PrivateFileTable("tenant_change_attachments","attachment_id","request_id","tenant-change"), new PrivateFileTable("support_attachments","attachment_id","support_request_id","support") }));
        services.AddIntegrationRetention<PlatformTenantDbContext>(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        // Encryption keys of personal data (phone, contact e-mail); Production refuses to start without them.
        services.AddSingleton(BizConnect.Protection.PersonalData.Configure(configuration));
        services.AddTenantSession();
        services.AddDbContext<PlatformTenantDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddScoped<BizConnect.PlatformTenant.Application.Tenants.ITenantLiveUsageReader, Identity.TenantLiveUsageReader>();
        services.AddScoped<IPlatformCatalogRepository, PlatformCatalogRepository>();
        services.AddScoped<BizConnect.PlatformTenant.Application.AiAdministration.IAiAdministrationDeletionGuard, AiAdministrationDeletionGuard>();
        services.AddScoped<IAssociationRegistrationRepository, AssociationRegistrationRepository>();
        services.AddScoped<IAdminTenantSetup, AdminTenantSetup>();
        var iamOptions = new IamTransportOptions
        {
            Address = configuration["PlatformIntegration:IamBaseUrl"] ?? string.Empty,
            TimeoutSeconds = ReadInt(
                configuration,
                $"{IamTransportOptions.SectionName}:TimeoutSeconds",
                10)
        };
        var outboxOptions = new OutboxProcessorOptions
        {
            LeaseSeconds = ReadInt(configuration, $"{OutboxProcessorOptions.SectionName}:LeaseSeconds", 30),
            Enabled = ReadBool(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:Enabled",
                false),
            BatchSize = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:BatchSize",
                20),
            PollingDelaySeconds = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:PollingDelaySeconds",
                10),
            MaxRetryCount = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:MaxRetryCount",
                8),
            BaseRetryDelaySeconds = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:BaseRetryDelaySeconds",
                5),
            MaxRetryDelaySeconds = ReadInt(
                configuration,
                $"{OutboxProcessorOptions.SectionName}:MaxRetryDelaySeconds",
                900)
        };
        if (iamOptions.TimeoutSeconds is < 1 or > 120
            || outboxOptions.LeaseSeconds <= iamOptions.TimeoutSeconds + OutboxProcessorOptions.LeaseSafetyMarginSeconds
            || outboxOptions.LeaseSeconds > 3600
            || outboxOptions.BatchSize is < 1 or > 200
            || outboxOptions.PollingDelaySeconds is < 1 or > 3600
            || outboxOptions.MaxRetryCount is < 1 or > 100
            || outboxOptions.BaseRetryDelaySeconds is < 1 or > 3600
            || outboxOptions.MaxRetryDelaySeconds < outboxOptions.BaseRetryDelaySeconds
            || (outboxOptions.Enabled
                && !Uri.TryCreate(iamOptions.Address, UriKind.Absolute, out _)))
        {
            throw new InvalidOperationException(
                "PlatformIntegration and OutboxProcessor configuration is invalid.");
        }

        services.AddSingleton<IOptions<IamTransportOptions>>(Options.Create(iamOptions));
        services.AddSingleton<IOptions<OutboxProcessorOptions>>(Options.Create(outboxOptions));
        services.AddHttpClient<PlatformMachineClient>(client => client.Timeout = TimeSpan.FromSeconds(iamOptions.TimeoutSeconds))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["Authorization"]);
        // Account provisioning includes bounded Notification gRPC/REST delivery after IAM commits.
        // Keep the existing outbox transport deadline/lease unchanged.
        services.AddHttpClient("IamAdministratorProvisioning", client => client.Timeout = TimeSpan.FromSeconds(110))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
        services.AddScoped<IIamTenantAccessService>(provider => provider.GetRequiredService<PlatformMachineClient>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Integration.ITenantStorageProvisioner, ServiceTenantStorage>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Integration.ISubscriptionInvoiceCancellation, SubscriptionInvoiceCancellation>();
        services.AddScoped<IPlatformListQueries, PlatformListQueries>();
        services.AddHttpClient<ISystemHealthReader, PrometheusHealthReader>(client => {
            client.Timeout = TimeSpan.FromSeconds(3); client.MaxResponseContentBufferSize = 262144;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddScoped<BizConnect.PlatformTenant.Application.Support.IAssociationSupportInbox, AssociationSupportInbox>();
        services.AddScoped<ITenantActivationRepository, TenantActivationRepository>();
        services.AddScoped<ITenantWorkspaceRepository, TenantWorkspaceRepository>();
        services.AddScoped<ITenantChangeRequestRepository, TenantChangeRequestRepository>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Tenants.TenantChangeRequestService>();
        services.AddScoped<BizConnect.PlatformTenant.Infrastructure.Identity.AssociationVerificationService>();
        services.AddScoped<BizConnect.PlatformTenant.Application.TenantSites.ITenantSiteStore, TenantSiteStore>();
        services.AddSingleton<BizConnect.PlatformTenant.Application.TenantSites.ITenantSiteSettings, ConfiguredTenantSiteSettings>();
        services.AddScoped<ITenantOperationalGate, TenantOperationalGate>();
        services.AddScoped<OutboxMessageRepository>();
        services.AddScoped<IOutboxMessageRepository>(p => p.GetRequiredService<OutboxMessageRepository>());
        services.AddScoped<InvoiceOutboxDispatcher>();
        services.AddScoped<IInitialSubscriptionPayment, InitialSubscriptionPayment>();
        services.AddScoped<ITenantOperationsRepository, TenantOperationsRepository>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.Community.Queries.IVotingCapabilityReader, VotingCapabilityReader>();
        services.AddScoped<BizConnect.PlatformTenant.Application.PlatformCatalog.IQuotaPolicyReader, QuotaPolicyReader>();
        services.AddScoped<BizConnect.PlatformTenant.Application.PlatformCatalog.IPackageCapabilityReader, PackageCapabilityReader>();
        services.AddScoped<IAiEntitlementSource, AiEntitlementSource>();
        services.AddScoped<AiEntitlementSync>();
        services.AddHttpClient<BizConnect.PlatformTenant.Application.AiAdministration.IAiAdministrationClient, AiAdministrationClient>(client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
        services.AddHttpClient<IAiEntitlementClient, AiEntitlementClient>(client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<ISupportRepository, SupportRepository>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Support.ISupportConversationRepository, SupportConversationRepository>();
        services.AddHttpClient("SupportNotifications", client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddScoped<SupportNoticeDispatcher>();
        services.AddHostedService<SupportWorkflowWorker>();
        services.AddScoped<IOutboxDispatcher, IamOutboxDispatcher>();
        services.AddHostedService<IamOutboxBackgroundService>();
        services.AddHostedService<PlatformIntegrationWorker>();
        services.AddScoped<Delivery.BillingInvoiceEvents>();
        services.AddSingleton(Delivery.RabbitMqOptions.Read(configuration));
        services.AddHostedService<Delivery.BillingInvoiceWorker>();
        services.AddHostedService<SubscriptionTermWorker>();
        services.AddHostedService<AiEntitlementSyncWorker>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.B2B.IReferralCapabilityReader, BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories.ReferralCapabilityReader>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Insights.IInsightsReader,Persistence.InsightsReader>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Integration.ISubscriptionInvoiceSynchronization, Identity.SubscriptionInvoiceSynchronization>();
        return services;
    }

    private static int ReadInt(IConfiguration configuration, string key, int defaultValue) =>
        int.TryParse(configuration[key], out var value) ? value : defaultValue;

    private static bool ReadBool(IConfiguration configuration, string key, bool defaultValue) =>
        bool.TryParse(configuration[key], out var value) ? value : defaultValue;
}
