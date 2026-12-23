using Microsoft.Extensions.Hosting;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Seeding;
using BizConnect.Persistence;
using BizConnect.Caching;
using BizConnect.Tenancy;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiContext;
using BizConnect.CompanyMembership.Application.Features.B2B;
using BizConnect.CompanyMembership.Application.Features.Community;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.PublicLanding;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Infrastructure.External;
using BizConnect.CompanyMembership.Infrastructure.Messaging;
using BizConnect.CompanyMembership.Infrastructure.Persistence.Stores;
namespace BizConnect.CompanyMembership.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOwnedDatabase<CompanyMembershipDbContext>(options => new CompanyMembershipDbContext(options));
        services.AddHostedService<CompanyMembershipSeedStartup>();
        services.AddIntegrationRetention<CompanyMembershipDbContext>(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        // Encryption keys of personal data (tax id, contact e-mail, phone); Production refuses to start without them.
        services.AddSingleton(BizConnect.Protection.PersonalData.Configure(configuration));
        // Registry reads use their own small pool: they run while EF opens a connection and must not recurse into it.
        services.AddSingleton(sp => TenantSchemaRegistry.Create(connectionString, sp.GetService<TimeProvider>() ?? TimeProvider.System, "public.membership_tenant_schemas", "membership-tenant-registry"));
        services.AddSingleton<ITenantSchemaLookup>(sp => sp.GetRequiredService<TenantSchemaRegistry>());
        // Platform-wide tables are schema-qualified; service-wide work cannot reach association tables without a scope.
        services.AddSingleton<ITenantSearchPath>(sp => new SchemaTenantSearchPath(sp.GetRequiredService<TenantSchemaRegistry>(), "pg_catalog"));
        services.AddSingleton(sp => new TenantSchemaProvisioner(connectionString, sp.GetRequiredService<TenantSchemaRegistry>(), (connection, schema) => new CompanyMembershipAssociationDbContext(TenantSchemaProvisioner.Options<CompanyMembershipAssociationDbContext>(connection, schema)), "membership-tenant-schema", MembershipAssociationBaseline.InitializeAsync));
        services.AddSingleton<TenantWorkScopes>();
        services.AddSingleton<TenantFanOut>();
        services.AddTenantSession();
        services.AddDbContext<CompanyMembershipDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddScoped<CompanyStore>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.MembershipNotices.IReminderScanStore, ReminderScanStore>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.IMembershipMaintenanceStore, MembershipMaintenanceStore>();
        services.AddScoped<ICompanyDataStore>(sp => sp.GetRequiredService<CompanyStore>());
        services.AddScoped<ICompanyQueryStore>(sp => sp.GetRequiredService<CompanyStore>());
        services.AddScoped<IRegistrationStore, RegistrationStore>();
        services.AddScoped<IVerificationStore, VerificationStore>();
        services.AddScoped<ICompanyDirectoryStore, CompanyDirectoryStore>();
        services.AddScoped<IMembershipStore, MembershipStore>();
        services.AddScoped<IKnowledgeDocumentStore, KnowledgeDocumentStore>();
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.MembershipTermExpiryWorker>();
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.PackagePurchaseOverdueWorker>();
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.PackagePaymentSynchronizationWorker>();
        services.AddSingleton<BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments.RequiredDocumentEnforcementSignal>();
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.RequiredDocumentEnforcementWorker>();
        services.AddScoped<BizConnect.CompanyMembership.Infrastructure.External.PlatformMembershipQuotaClient>(provider => new BizConnect.CompanyMembership.Infrastructure.External.PlatformMembershipQuotaClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 16384 }, configuration, provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(), provider.GetRequiredService<TimeProvider>(), provider.GetService<Microsoft.AspNetCore.Http.IHttpContextAccessor>()?.HttpContext?.Request.Headers["X-Correlation-ID"].ToString()));
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.MembershipQuota.IPlatformMembershipQuota>(provider => provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.External.PlatformMembershipQuotaClient>());
        services.AddScoped<BizConnect.CompanyMembership.Application.IntegrationEvents.IAssociationNameLookup>(provider => provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.External.PlatformMembershipQuotaClient>());
        services.AddSingleton<BizConnect.CompanyMembership.Application.Features.Documents.IDocumentStorage, BizConnect.CompanyMembership.Infrastructure.External.DevelopmentDocumentStorage>();
        services.AddScoped<Application.Features.Community.ICommunityLookupReader, BizConnect.CompanyMembership.Infrastructure.Persistence.Stores.CommunityLookupStore>();
        services.AddScoped<Application.Features.Community.ICommunityParticipantDirectory, BizConnect.CompanyMembership.Infrastructure.Persistence.Stores.CommunityParticipantStore>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.AiContext.IAiMembershipSnapshotSource, BizConnect.CompanyMembership.Infrastructure.Persistence.Stores.AiMembershipSnapshotStore>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.AiAssistant.IAiAssistantClient>(provider => new BizConnect.CompanyMembership.Infrastructure.External.AiAssistantClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(configuration.GetValue<int?>("AiAssistant:TimeoutSeconds") ?? 210), MaxResponseContentBufferSize = 1048576 }, configuration, provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(), provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<IKnowledgeDocumentStore>(), provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<BizConnect.CompanyMembership.Infrastructure.External.AiAssistantClient>>()));
        var knowledgeOptions = new BizConnect.CompanyMembership.Application.Features.Knowledge.AssociationKnowledgeOptions(configuration.GetValue<long>("AssociationKnowledge:MaxFileBytes"), configuration.GetValue<int>("AssociationKnowledge:MaxDocumentsPerTenant"), configuration.GetSection("AssociationKnowledge:AllowedFileTypes").Get<string[]>() ?? [], configuration.GetValue<long>("AssociationKnowledge:RequestOverheadBytes"), TimeSpan.FromSeconds(configuration.GetValue<int>("AssociationKnowledge:ProcessingLeaseSeconds")), configuration.GetValue<int>("AssociationKnowledge:MaxPages"), configuration.GetValue<int>("AssociationKnowledge:CharactersPerPage"));
        if (knowledgeOptions.MaxFileBytes <= 0 || knowledgeOptions.MaxDocumentsPerTenant <= 0 || knowledgeOptions.RequestOverheadBytes <= 0 || knowledgeOptions.ProcessingLease <= TimeSpan.Zero || knowledgeOptions.MaxPages <= 0 || knowledgeOptions.CharactersPerPage <= 0 || knowledgeOptions.AllowedFileTypes.Count == 0 || knowledgeOptions.AllowedFileTypes.Any(x => !x.StartsWith('.')) || configuration.GetValue<int>("AssociationKnowledge:AiTimeoutSeconds") <= 0)
            throw new InvalidOperationException("AssociationKnowledge upload settings must be configured.");
        services.AddSingleton(knowledgeOptions);
        services.AddSingleton<BizConnect.CompanyMembership.Application.Features.Knowledge.IAssociationKnowledgeOptions>(knowledgeOptions);
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Knowledge.IAiKnowledgeClient>(provider => new BizConnect.CompanyMembership.Infrastructure.External.AiKnowledgeClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(configuration.GetValue<int>("AssociationKnowledge:AiTimeoutSeconds")), MaxResponseContentBufferSize = 65536 }, configuration, provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(), provider.GetRequiredService<TimeProvider>()));
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.AiMembershipSyncWorker>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.AiContext.IAiMembershipProjectionClient>(provider => new BizConnect.CompanyMembership.Infrastructure.External.AiMembershipProjectionClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 16384 }, configuration, provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(BizConnect.CompanyMembership.Infrastructure.Messaging.RabbitMqOptions.Read(configuration));
        services.AddSingleton<BizConnect.CompanyMembership.Infrastructure.Messaging.RabbitMqConnection>();
        services.AddSingleton<BizConnect.CompanyMembership.Infrastructure.Messaging.NotificationBrokerPublisher>();
        services.AddSingleton<BizConnect.CompanyMembership.Infrastructure.Messaging.BillingInboxConsumer>();
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.BillingInboxWorker>();
        services.AddSingleton<BizConnect.CompanyMembership.Infrastructure.External.JwtIamCompanyOwnerCredentials>();
        services.AddScoped<BizConnect.CompanyMembership.Application.IntegrationEvents.IIamCompanyOwnerClient>(provider => new BizConnect.CompanyMembership.Infrastructure.External.IamCompanyOwnerClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 16384 }, provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.External.JwtIamCompanyOwnerCredentials>(), configuration));
        services.AddScoped<BizConnect.CompanyMembership.Infrastructure.External.IamCompanyOwnerLookup>(provider => new BizConnect.CompanyMembership.Infrastructure.External.IamCompanyOwnerLookup(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 262144 }, provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.External.JwtIamCompanyOwnerCredentials>(), configuration));
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Companies.ICompanyOwnerLookup>(provider => provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.External.IamCompanyOwnerLookup>());
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Companies.ICompanyRepresentativeLookup>(provider => provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.External.IamCompanyOwnerLookup>());
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Registrations.IRegistrationApplicantLookup>(provider => provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.External.IamCompanyOwnerLookup>());
        services.AddMemoryCache();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Companies.ITaxRegistry>(provider => new BizConnect.CompanyMembership.Infrastructure.External.VietQrTaxRegistry(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 65536 }, provider.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>(), configuration));
        services.AddScoped<BizConnect.CompanyMembership.Infrastructure.Messaging.MembershipInvitationDispatcher>();
        services.AddScoped<IInvitationOutboxPublisher>(p => p.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.Messaging.MembershipInvitationDispatcher>());
        services.AddScoped<BizConnect.CompanyMembership.Application.IntegrationEvents.IMembershipInvitationDelivery>(provider => provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.Messaging.MembershipInvitationDispatcher>());
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.MembershipInvitationWorker>();
        // Business Owner notifications (in-app + renewal reminder email) from committed membership facts.
        services.AddScoped<BizConnect.CompanyMembership.Application.IntegrationEvents.IMembershipNotificationSender>(provider => new BizConnect.CompanyMembership.Infrastructure.External.NotificationMembershipEventsClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = BizConnect.CompanyMembership.Infrastructure.External.NotificationMembershipEventsClient.EmailWait + TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 16384 }, configuration, provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(), provider.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.Messaging.NotificationBrokerPublisher>()));
        services.AddScoped<BizConnect.CompanyMembership.Infrastructure.Messaging.MembershipNotificationDispatcher>();
        services.AddScoped<IMembershipOutboxPublisher>(p => p.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.Messaging.MembershipNotificationDispatcher>());
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.MembershipNotificationWorker>();
        services.AddScoped<BizConnect.CompanyMembership.Infrastructure.Messaging.CompanyOwnerOutboxDispatcher>();
        services.AddScoped<ICompanyOwnerOutboxPublisher>(p => p.GetRequiredService<BizConnect.CompanyMembership.Infrastructure.Messaging.CompanyOwnerOutboxDispatcher>());
        services.AddHostedService<BizConnect.CompanyMembership.Infrastructure.Messaging.CompanyOwnerOutboxWorker>();
        services.AddHealthChecks().AddCheck<BizConnect.CompanyMembership.Infrastructure.Messaging.CompanyReadiness>("company_readiness", tags: ["ready"]);
        services.AddSingleton<BizConnect.CompanyMembership.Application.IntegrationEvents.IBillingCallCredentials, BizConnect.CompanyMembership.Infrastructure.External.JwtBillingCallCredentials>();
        services.AddScoped<BizConnect.CompanyMembership.Application.IntegrationEvents.IBillingMembershipFeeClient>(provider => new BizConnect.CompanyMembership.Infrastructure.External.BillingMembershipFeeClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 262144 }, provider.GetRequiredService<BizConnect.CompanyMembership.Application.IntegrationEvents.IBillingCallCredentials>(), configuration["BillingApi:BaseUrl"], configuration["BillingApi:AllowedAuthority"]));
        services.AddScoped<BizConnect.CompanyMembership.Application.Common.ITargetTenantValidation, BizConnect.CompanyMembership.Infrastructure.External.PlatformTargetTenantValidation>();
        services.AddSingleton<BizConnect.CompanyMembership.Application.Common.IIamIdentity>(_ => new BizConnect.CompanyMembership.Infrastructure.External.IamHttpIdentity(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 262144 }, configuration["IamApi:BaseUrl"], configuration));
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.B2B.IB2BSnapshotStore, BizConnect.CompanyMembership.Infrastructure.Persistence.Stores.B2BSnapshotStore>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Insights.IInsightsStore, Persistence.Stores.InsightsStore>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Common.IAdminActivityLog, Persistence.Stores.AdminActivityLog>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.PublicLanding.IPublicLandingStore, Persistence.Stores.PublicLandingStore>();
        services.AddScoped<Persistence.Stores.EngagementSignalStore>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Insights.IEngagementSignalReader>(sp => sp.GetRequiredService<Persistence.Stores.EngagementSignalStore>());
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Insights.IEngagementMemberReader>(sp => sp.GetRequiredService<Persistence.Stores.EngagementSignalStore>());
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.Insights.IEngagementRenewalReader, Persistence.Stores.EngagementRenewalStore>();
        services.AddScoped<CompanyMembershipSeed>();
        return services;
    }
}
