using Microsoft.Extensions.Hosting;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Seeding;
using BizConnect.Persistence;
using BizConnect.Tenancy;
using BizConnect.Caching;
using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;

using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;

using BizConnect.PlatformTenant.Application.Features.SupportRequests;

using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.AiEntitlements;

using BizConnect.PlatformTenant.Application.Common;

using BizConnect.PlatformTenant.Application.Policies;
using Microsoft.Extensions.DependencyInjection.Extensions;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

using BizConnect.Storage;

using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using BizConnect.PlatformTenant.Infrastructure.External;
using BizConnect.PlatformTenant.Infrastructure.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BizConnect.PlatformTenant.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPrivateFileStorage();
        services.AddOwnedDatabase<PlatformTenantDbContext>(options => new PlatformTenantDbContext(options));
        services.AddHostedService<PlatformTenantSeedStartup>();
        services.AddIntegrationRetention<PlatformTenantDbContext>(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        // Encryption keys of personal data (phone, contact e-mail); Production refuses to start without them.
        services.AddSingleton(BizConnect.Protection.PersonalData.Configure(configuration));
        services.AddTenantSession();
        services.AddDbContext<PlatformTenantDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.TenantUsage.ITenantLiveUsageReader, External.TenantLiveUsageReader>();
        services.AddScoped<PlatformCatalogStore>();
        services.AddScoped<IPlanCatalogStore>((provider) => provider.GetRequiredService<PlatformCatalogStore>());
        services.AddScoped<IFeatureCatalogStore>((provider) => provider.GetRequiredService<PlatformCatalogStore>());
        services.AddScoped<IQuotaCatalogStore>((provider) => provider.GetRequiredService<PlatformCatalogStore>());
        services.AddScoped<ICatalogWriteStore>((provider) => provider.GetRequiredService<PlatformCatalogStore>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.AiAdministration.IAiAdministrationDeletionGuard, AiAdministrationDeletionGuard>();
        services.AddScoped<IAssociationRegistrationStore, AssociationRegistrationStore>();
        services.AddScoped<IManagedTenantStore, ManagedTenantStore>();
        services.AddScoped<IAdministratorProvisioning, AdministratorProvisioning>();
        var iamOptions = new IamTransportOptions
        {
            Address = configuration["PlatformIntegration:IamBaseUrl"] ?? string.Empty,
            TimeoutSeconds = ReadInt(configuration, $"{IamTransportOptions.SectionName}:TimeoutSeconds", 10)
        };
        var outboxOptions = new OutboxProcessorOptions
        {
            LeaseSeconds = ReadInt(configuration, $"{OutboxProcessorOptions.SectionName}:LeaseSeconds", 30),
            Enabled = ReadBool(configuration, $"{OutboxProcessorOptions.SectionName}:Enabled", false),
            BatchSize = ReadInt(configuration, $"{OutboxProcessorOptions.SectionName}:BatchSize", 20),
            PollingDelaySeconds = ReadInt(configuration, $"{OutboxProcessorOptions.SectionName}:PollingDelaySeconds", 10),
            MaxRetryCount = ReadInt(configuration, $"{OutboxProcessorOptions.SectionName}:MaxRetryCount", 8),
            BaseRetryDelaySeconds = ReadInt(configuration, $"{OutboxProcessorOptions.SectionName}:BaseRetryDelaySeconds", 5),
            MaxRetryDelaySeconds = ReadInt(configuration, $"{OutboxProcessorOptions.SectionName}:MaxRetryDelaySeconds", 900)
        };
        if (iamOptions.TimeoutSeconds is < 1 or > 120 || outboxOptions.LeaseSeconds <= iamOptions.TimeoutSeconds + OutboxProcessorOptions.LeaseSafetyMarginSeconds || outboxOptions.LeaseSeconds > 3600 || outboxOptions.BatchSize is < 1 or > 200 || outboxOptions.PollingDelaySeconds is < 1 or > 3600 || outboxOptions.MaxRetryCount is < 1 or > 100 || outboxOptions.BaseRetryDelaySeconds is < 1 or > 3600 || outboxOptions.MaxRetryDelaySeconds < outboxOptions.BaseRetryDelaySeconds || (outboxOptions.Enabled && !Uri.TryCreate(iamOptions.Address, UriKind.Absolute, out _)))
        {
            throw new InvalidOperationException("PlatformIntegration and OutboxProcessor configuration is invalid.");
        }

        services.AddSingleton<IOptions<IamTransportOptions>>(Options.Create(iamOptions));
        services.AddSingleton<IOptions<OutboxProcessorOptions>>(Options.Create(outboxOptions));
        services.AddHttpClient<PlatformMachineClient>(client => client.Timeout = TimeSpan.FromSeconds(iamOptions.TimeoutSeconds)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        // Account provisioning includes bounded Notification gRPC/REST delivery after IAM commits.
        // Keep the existing outbox transport deadline/lease unchanged.
        services.AddHttpClient("IamAdministratorProvisioning", client => client.Timeout = TimeSpan.FromSeconds(110)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddScoped<IIamTenantAccessService>(provider => provider.GetRequiredService<PlatformMachineClient>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.IntegrationEvents.ITenantStorageProvisioner, ServiceTenantStorage>();
        services.AddScoped<ITenantStore, TenantStore>();
        services.AddScoped<SubscriptionStore>();
        services.AddScoped<ISubscriptionReadStore>((provider) => provider.GetRequiredService<SubscriptionStore>());
        services.AddScoped<ISubscriptionDetailStore>((provider) => provider.GetRequiredService<SubscriptionStore>());
        services.AddScoped<ISubscriptionWriteStore>((provider) => provider.GetRequiredService<SubscriptionStore>());
        services.AddScoped<ISubscriptionSessionStore>((provider) => provider.GetRequiredService<SubscriptionStore>());
        services.AddScoped<ISubscriptionMaintenanceStore>((provider) => provider.GetRequiredService<SubscriptionStore>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.IntegrationEvents.ISubscriptionInvoiceCancellation, SubscriptionInvoiceCancellation>();
        services.AddScoped<IPlatformListStore, PlatformListStore>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.SupportRequests.IAssociationSupportInbox, AssociationSupportStore>();
        services.AddScoped<TenantActivationStore>();
        services.AddScoped<ITenantActivationStore>((provider) => provider.GetRequiredService<TenantActivationStore>());
        services.AddScoped<IActivationSessionStore>((provider) => provider.GetRequiredService<TenantActivationStore>());
        services.AddScoped<ITenantWorkspaceStore, TenantWorkspaceStore>();
        services.AddScoped<ITenantChangeRequestStore, TenantChangeRequestStore>();
        services.AddScoped<BizConnect.PlatformTenant.Infrastructure.Persistence.Stores.AssociationVerificationStore>();
        services.AddScoped<IAssociationVerificationReader>(p => p.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.Stores.AssociationVerificationStore>());
        services.AddScoped<IAssociationVerificationFiles>(p => p.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.Stores.AssociationVerificationStore>());
        services.AddScoped<IAssociationVerificationWriter>(p => p.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.Stores.AssociationVerificationStore>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.AssociationVerification.IAssociationEnforcementTargets>(p => p.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.Stores.AssociationVerificationStore>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.AssociationVerification.IAssociationDocumentRequirements, AssociationDocumentRequirementsClient>();
        services.AddScoped<TenantSiteStore>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.TenantSites.ITenantSiteStore>(provider => provider.GetRequiredService<TenantSiteStore>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.TenantSites.ITenantSiteWriteStore>(provider => provider.GetRequiredService<TenantSiteStore>());
        services.AddSingleton<BizConnect.PlatformTenant.Application.Features.TenantSites.ITenantSiteSettings, ConfiguredTenantSiteSettings>();
        services.AddScoped<ITenantOperationalGate, BizConnect.PlatformTenant.Application.Policies.TenantOperationalPolicy>();
        services.AddScoped<ITenantPolicyStore, TenantPolicyStore>();
        services.AddScoped<OutboxMessageStore>();
        services.AddScoped<IOutboxMessageRepository>(p => p.GetRequiredService<OutboxMessageStore>());
        services.AddScoped<InvoiceOutboxDispatcher>();
        services.AddScoped<IInvoiceOutboxTransport>((provider) => provider.GetRequiredService<InvoiceOutboxDispatcher>());
        services.AddScoped<IProvisioningMaintenanceStore, ProvisioningMaintenanceStore>();
        services.AddScoped<IInitialPaymentStore, InitialPaymentStore>();
        services.AddScoped<ISubscriptionBillingClient, SubscriptionBillingClient>();
        services.AddScoped<BizConnect.PlatformTenant.Infrastructure.Persistence.Stores.TenantOperationsStore>();
        services.AddScoped<ITenantOperationsReader>(p => p.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.Stores.TenantOperationsStore>());
        services.AddScoped<ITenantOperationsWriter>(p => p.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.Stores.TenantOperationsStore>());
        services.AddScoped<IAiEntitlementStore, AiEntitlementStore>();
        services.AddScoped<IAiEntitlementSettings, AiEntitlementSettings>();
        services.AddHttpClient<BizConnect.PlatformTenant.Application.Features.AiAdministration.IAiAdministrationClient, AiAdministrationClient>(client => client.Timeout = TimeSpan.FromSeconds(95)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddHttpContextAccessor();
        services.AddHttpClient<BizConnect.PlatformTenant.Application.Features.AiAdministration.IObservedEngagementTrainingReader, ObservedEngagementTrainingReader>(client => client.Timeout = TimeSpan.FromSeconds(95)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddHttpClient<IAiEntitlementClient, AiEntitlementClient>(client => client.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        // Both act with the caller's own bearer token (ICallerAuthorization is provided by the host).
        services.AddHttpClient<BizConnect.PlatformTenant.Application.Features.SupportRequests.ICompanySupportRelations, CompanySupportRelations>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 1048576;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddHttpClient<BizConnect.PlatformTenant.Application.Features.AssociationVerification.IAssociationDocumentCatalog, AssociationDocumentCatalogClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 262144;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddScoped<ISupportRequestStore, SupportRequestStore>();
        services.AddScoped<SupportConversationStore>();
        services.AddScoped<ISupportMessageStore>((provider) => provider.GetRequiredService<SupportConversationStore>());
        services.AddScoped<ISupportAttachmentStore>((provider) => provider.GetRequiredService<SupportConversationStore>());
        services.AddScoped<ISupportWriteStore>((provider) => provider.GetRequiredService<SupportConversationStore>());
        services.AddHttpClient("SupportNotifications", client => client.Timeout = TimeSpan.FromSeconds(10)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        services.AddScoped<SupportNoticeStore>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.SupportNotifications.ISupportNoticeOutbox>(provider => provider.GetRequiredService<SupportNoticeStore>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.SupportNotifications.ISupportNoticeReader>(provider => provider.GetRequiredService<SupportNoticeStore>());
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.SupportNotifications.ISupportNoticeRecipients, SupportNoticeRecipients>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.SupportNotifications.IInAppNoticeSender, InAppNoticeSender>();
        services.AddHostedService<SupportWorkflowWorker>();
        services.AddScoped<IOutboxDispatcher, IamOutboxDispatcher>();
        services.AddHostedService<IamOutboxBackgroundService>();
        services.AddHostedService<PlatformIntegrationWorker>();
        services.AddScoped<Messaging.BillingInvoiceEvents>();
        services.AddScoped<IBillingInboxTransport>(provider => provider.GetRequiredService<Messaging.BillingInvoiceEvents>());
        services.AddScoped<IBillingInboxRecovery, Messaging.BillingInboxRecovery>();
        services.AddSingleton(Messaging.RabbitMqOptions.Read(configuration));
        services.AddHostedService<Messaging.BillingInvoiceWorker>();
        services.AddHostedService<SubscriptionTermWorker>();
        services.AddHostedService<AiEntitlementSyncWorker>();
        services.AddHostedService<Messaging.AssociationDocumentEnforcementWorker>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.Insights.IInsightsStore, Persistence.Stores.InsightsStore>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Common.IAdminActivityLog, Persistence.Stores.AdminActivityLog>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices.ISubscriptionInvoiceSource, SubscriptionInvoiceSource>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices.ISubscriptionInvoiceCancellationStore, SubscriptionInvoiceCancellationStore>();
        services.AddScoped<ITenantAccessAuthorizer, TenantAccessPolicy>();
        services.TryAddScoped<ITenantStorageProvisioner, SharedTenantStorage>();
        services.AddScoped<BizConnect.PlatformTenant.Application.Features.TenantAvailability.ITenantAvailabilityStore, TenantAvailabilityStore>();
        services.AddScoped<PlatformTenantSeed>();
        return services;
    }

    private static int ReadInt(IConfiguration configuration, string key, int defaultValue) => int.TryParse(configuration[key], out var value) ? value : defaultValue;
    private static bool ReadBool(IConfiguration configuration, string key, bool defaultValue) => bool.TryParse(configuration[key], out var value) ? value : defaultValue;
}
