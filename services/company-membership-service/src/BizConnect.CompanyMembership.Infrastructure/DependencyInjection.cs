using BizConnect.Caching;
using BizConnect.Tenancy;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CompanyMembership.Infrastructure;

public static class MembershipTenantCutover
{
    /// <summary>Association tables move to the association schema; platform-wide tables and messages stay in public.</summary>
    public static TenantCutoverModel Model()
    {
        using var db = new CompanyMembershipDbContext(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql().Options);
        var tables = db.Model.GetEntityTypes().Where(e => !CompanyMembershipDbContext.SharedEntities.Contains(e.ClrType))
            .Select(e => e.GetTableName()!).Distinct().ToArray();
        return new(tables, []);
    }
}

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        // Encryption keys of personal data (tax id, contact e-mail, phone); Production refuses to start without them.
        services.AddSingleton(BizConnect.Protection.PersonalData.Configure(configuration));
        var storage = new TenantSchemaSettings(TenantSchemaNames.Mode(configuration));
        services.AddSingleton(storage);
        // Registry reads use their own small pool: they run while EF opens a connection and must not recurse into it.
        services.AddSingleton(sp => TenantSchemaRegistry.Create(connectionString, sp.GetService<TimeProvider>() ?? TimeProvider.System,
            "public.membership_tenant_schemas", "membership-tenant-registry"));
        services.AddSingleton<ITenantSchemaLookup>(sp => sp.GetRequiredService<TenantSchemaRegistry>());
        // Platform-wide tables are schema-qualified; service-wide work cannot reach association tables without a scope.
        services.AddSingleton<ITenantSearchPath>(sp => new SchemaTenantSearchPath(storage.Mode, sp.GetRequiredService<TenantSchemaRegistry>(), "pg_catalog"));
        services.AddSingleton(sp => new TenantSchemaProvisioner(connectionString, sp.GetRequiredService<TenantSchemaRegistry>(),
            (connection, schema) => new CompanyMembershipAssociationDbContext(TenantSchemaProvisioner.Options<CompanyMembershipAssociationDbContext>(connection, schema)),
            "membership-tenant-schema"));
        services.AddSingleton(sp => new TenantSchemaCutover(sp.GetRequiredService<TenantSchemaRegistry>(), sp.GetRequiredService<TenantSchemaProvisioner>(),
            MembershipTenantCutover.Model()));
        services.AddSingleton<TenantWorkScopes>();
        services.AddSingleton<TenantFanOut>();
        services.AddTenantSession();
        services.AddDbContext<CompanyMembershipDbContext>((sp, options) =>
            options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddScoped<Application.Business.ICompanyStore, Business.CompanyStore>();
        services.AddSingleton(new Application.Business.MembershipBenefitClock(TimeZoneInfo.FindSystemTimeZoneById(
            configuration["MembershipBenefits:TimeZone"] ?? throw new InvalidOperationException("MembershipBenefits:TimeZone must be configured."))));
        services.AddHostedService<Business.MembershipTermExpiryWorker>();
        services.AddHostedService<Business.PackagePurchaseOverdueWorker>();
        services.AddHostedService<Business.PackagePaymentSynchronizationWorker>();
        services.AddScoped<Application.Business.MembershipQuotaGuard>();
        services.AddScoped<Application.Business.IPlatformMembershipQuota>(provider =>
            new Business.PlatformMembershipQuotaClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 16384 }, configuration,
                provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(), provider.GetRequiredService<TimeProvider>(),
                provider.GetService<Microsoft.AspNetCore.Http.IHttpContextAccessor>()?.HttpContext?.Request.Headers["X-Correlation-ID"].ToString()));
        services.AddSingleton<Application.Business.IDocumentStorage, Business.DevelopmentDocumentStorage>();
        services.AddScoped<Application.Features.Community.Queries.ICommunityLookupReader, Business.CommunityLookupReader>();
        services.AddScoped<Application.Features.Community.Queries.ICommunityParticipantDirectory, Business.CommunityParticipantDirectory>();
        services.AddScoped<Application.Business.IAiMembershipSnapshotSource, Business.AiMembershipSnapshotSource>();
        services.AddScoped<Application.Business.IAiAssistantClient>(provider =>
            new Business.AiAssistantClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            { Timeout = TimeSpan.FromSeconds(65), MaxResponseContentBufferSize = 1048576 }, configuration,
                provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(), provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<Application.Business.ICompanyStore>(),
                provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<Business.AiAssistantClient>>()));
        services.AddScoped<Business.AiAssistantAccountReader>();
        services.AddScoped<Business.AiAssistantAccountTickets>();
        var knowledgeOptions = new Application.Business.AssociationKnowledgeOptions(
            configuration.GetValue<long>("AssociationKnowledge:MaxFileBytes"),
            configuration.GetValue<int>("AssociationKnowledge:MaxDocumentsPerTenant"),
            configuration.GetSection("AssociationKnowledge:AllowedFileTypes").Get<string[]>() ?? [],
            configuration.GetValue<long>("AssociationKnowledge:RequestOverheadBytes"),
            TimeSpan.FromSeconds(configuration.GetValue<int>("AssociationKnowledge:ProcessingLeaseSeconds")),
            configuration.GetValue<int>("AssociationKnowledge:MaxPages"),
            configuration.GetValue<int>("AssociationKnowledge:CharactersPerPage"));
        if (knowledgeOptions.MaxFileBytes <= 0 || knowledgeOptions.MaxDocumentsPerTenant <= 0
            || knowledgeOptions.RequestOverheadBytes <= 0 || knowledgeOptions.ProcessingLease <= TimeSpan.Zero || knowledgeOptions.MaxPages <= 0 || knowledgeOptions.CharactersPerPage <= 0
            || knowledgeOptions.AllowedFileTypes.Count == 0 || knowledgeOptions.AllowedFileTypes.Any(x => !x.StartsWith('.'))
            || configuration.GetValue<int>("AssociationKnowledge:AiTimeoutSeconds") <= 0)
            throw new InvalidOperationException("AssociationKnowledge upload settings must be configured.");
        services.AddSingleton(knowledgeOptions);
        services.AddScoped<Application.Business.IAiKnowledgeClient>(provider =>
            new Business.AiKnowledgeClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            { Timeout = TimeSpan.FromSeconds(configuration.GetValue<int>("AssociationKnowledge:AiTimeoutSeconds")),
                MaxResponseContentBufferSize = 65536 }, configuration,
                provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(), provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<Application.Business.AiContextSync>();
        services.AddHostedService<Business.AiMembershipSyncWorker>();
        services.AddScoped<Application.Business.IAiMembershipProjectionClient>(provider =>
            new Business.AiMembershipProjectionClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 16384 }, configuration,
                provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton(Delivery.RabbitMqOptions.Read(configuration));
        services.AddSingleton<Delivery.RabbitMqConnection>();
        services.AddSingleton<Delivery.NotificationBrokerPublisher>();
        services.AddSingleton<Delivery.BillingInboxConsumer>();
        services.AddHostedService<Delivery.BillingInboxWorker>();
        services.AddSingleton<Business.JwtIamCompanyOwnerCredentials>();
        services.AddScoped<Application.Business.IIamCompanyOwnerClient>(provider =>
            new Business.IamCompanyOwnerClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 16384 },
            provider.GetRequiredService<Business.JwtIamCompanyOwnerCredentials>(), configuration));
        services.AddScoped<Business.IamCompanyOwnerLookup>(provider =>
            new Business.IamCompanyOwnerLookup(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 262144 },
            provider.GetRequiredService<Business.JwtIamCompanyOwnerCredentials>(), configuration));
        services.AddScoped<Application.Business.ICompanyOwnerLookup>(provider =>
            provider.GetRequiredService<Business.IamCompanyOwnerLookup>());
        services.AddScoped<Application.Business.ICompanyRepresentativeLookup>(provider =>
            provider.GetRequiredService<Business.IamCompanyOwnerLookup>());
        services.AddScoped<Application.Business.IMembershipInvitationEmail>(provider =>
            new Business.NotificationMembershipInvitationClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 16384 }, configuration,
                provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(),
                provider.GetRequiredService<Delivery.NotificationBrokerPublisher>()));
        services.AddScoped<Delivery.MembershipInvitationEmailDispatcher>();
        services.AddScoped<Application.Business.IMembershipInvitationDelivery>(provider => provider.GetRequiredService<Delivery.MembershipInvitationEmailDispatcher>());
        services.AddHostedService<Delivery.MembershipInvitationEmailWorker>();
        // Business Owner notifications (in-app + renewal reminder email) from committed membership facts.
        services.AddScoped<Application.Business.IMembershipNotificationSender>(provider =>
            new Business.NotificationMembershipEventsClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 16384 }, configuration,
                provider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(),
                provider.GetRequiredService<Delivery.NotificationBrokerPublisher>()));
        services.AddScoped<Delivery.MembershipNotificationDispatcher>();
        services.AddScoped<Delivery.MembershipRenewalReminderScanner>();
        services.AddHostedService<Delivery.MembershipNotificationWorker>();
        services.AddScoped<Delivery.CompanyOwnerOutboxDispatcher>();
        services.AddHostedService<Delivery.CompanyOwnerOutboxWorker>();
        services.AddHealthChecks().AddCheck<Delivery.CompanyReadiness>("company_readiness", tags: ["ready"]);
        services.AddSingleton<Application.Business.IBillingCallCredentials, Business.JwtBillingCallCredentials>();
        services.AddScoped<Application.Business.IBillingMembershipFeeClient>(provider =>
            new Business.BillingMembershipFeeClient(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 262144 },
            provider.GetRequiredService<Application.Business.IBillingCallCredentials>(), configuration["BillingApi:BaseUrl"], configuration["BillingApi:AllowedAuthority"]));
        services.AddScoped<Application.Business.ITargetTenantValidation, Identity.PlatformTargetTenantValidation>();
        services.AddSingleton<Application.Business.IIamIdentity>(_ =>
            new Identity.IamHttpIdentity(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 262144 }, configuration["IamApi:BaseUrl"], configuration));
        services.AddScoped<BizConnect.CompanyMembership.Application.Features.B2B.IB2BSnapshotReader, BizConnect.CompanyMembership.Infrastructure.Business.B2BSnapshotReader>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Insights.IInsightsReader,Persistence.InsightsReader>();
        services.AddScoped<BizConnect.CompanyMembership.Application.PublicLanding.IPublicLandingReader,Persistence.PublicLandingReader>();
        services.AddScoped<Persistence.EngagementSignalReader>();
        services.AddScoped<BizConnect.CompanyMembership.Application.Insights.IEngagementSignalReader>(sp=>sp.GetRequiredService<Persistence.EngagementSignalReader>());
        services.AddScoped<BizConnect.CompanyMembership.Application.Insights.IEngagementMemberReader>(sp=>sp.GetRequiredService<Persistence.EngagementSignalReader>());
        return services;
    }
}

