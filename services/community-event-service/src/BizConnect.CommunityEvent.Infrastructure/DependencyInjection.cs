using BizConnect.CommunityEvent.Application.Features.Insights;
using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using Microsoft.Extensions.DependencyInjection.Extensions;
using BizConnect.Persistence;
using BizConnect.Storage;
using BizConnect.Caching;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using BizConnect.Tenancy;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Infrastructure.External;
using BizConnect.CommunityEvent.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CommunityEvent.Infrastructure;
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddScoped<Application.Common.ICommunityPackagePolicy, Application.Common.UnavailablePackagePolicy>();
        services.AddScoped<Application.Common.ICommunityAccessAuthorizer, Application.Common.CommunityAccessAuthorizer>();
        services.TryAddSingleton<Application.Features.CheckIn.IVenueCodeKey, Application.Features.CheckIn.UnavailableVenueCodeKey>();
        services.TryAddScoped<Application.Features.Events.IEventParticipantBoundary, Application.Features.Events.UnavailableEventBoundary>();
        services.TryAddScoped<Application.Features.Events.IEventFeeConfigurationBoundary, Application.Features.Events.UnavailableEventBoundary>();
        services.TryAddScoped<Application.Features.Events.IEventPaymentCancellation, Application.Features.Events.UnavailableEventBoundary>();
        services.TryAddScoped<Application.Features.Voting.IVotingFeatureGate, Application.Features.Voting.UnavailableVotingBoundary>();
        services.TryAddScoped<Application.Features.Voting.IVotingEligibilityProvider, Application.Features.Voting.UnavailableVotingBoundary>();
        services.TryAddScoped<Application.Features.Voting.IVotingMembershipResolver, Application.Features.Voting.UnavailableVotingBoundary>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<Application.Features.Content.IContentMembershipBoundary, Application.Features.Content.UnavailableContentMembershipBoundary>();
        services.AddScoped<IAnnouncementDeliveryStore, AnnouncementDeliveryStore>();
        services.AddScoped<IAnnouncementObjectStore, AnnouncementObjectStore>();
        services.AddPrivateFileStorage();
        services.AddScoped(sp => new PrivateFileCutover<CommunityEventDbContext>(sp.GetRequiredService<CommunityEventDbContext>(), sp.GetRequiredService<IPrivateFileStorage>(), new[] { new PrivateFileTable("article_files", "file_id", "tenant_id", "article") }));
        services.AddIntegrationRetention<CommunityEventDbContext>(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        var storage = new TenantSchemaSettings(TenantSchemaNames.Mode(configuration));
        services.AddSingleton(storage);
        // Registry reads use their own small pool: they run while EF opens a connection and must not recurse into it.
        services.AddSingleton(sp => TenantSchemaRegistry.Create(connectionString, sp.GetService<TimeProvider>() ?? TimeProvider.System, "public.community_tenant_schemas", "community-tenant-registry"));
        services.AddSingleton<ITenantSchemaLookup>(sp => sp.GetRequiredService<TenantSchemaRegistry>());
        // Every Community table belongs to an association, so service-wide work keeps public (registry, health checks).
        services.AddSingleton<ITenantSearchPath>(sp => new SchemaTenantSearchPath(storage.Mode, sp.GetRequiredService<TenantSchemaRegistry>(), "public"));
        // Association schemas replay every Community migration.
        services.AddSingleton(sp => new TenantSchemaProvisioner(connectionString, sp.GetRequiredService<TenantSchemaRegistry>(), (connection, schema) => new CommunityEventDbContext(TenantSchemaProvisioner.Options<CommunityEventDbContext>(connection, schema)), "community-tenant-schema"));
        services.AddSingleton(sp => new TenantSchemaCutover(sp.GetRequiredService<TenantSchemaRegistry>(), sp.GetRequiredService<TenantSchemaProvisioner>(), CommunityTenantCutover.Model()));
        services.AddSingleton<TenantWorkScopes>();
        services.AddSingleton<TenantFanOut>();
        services.AddTenantSession();
        services.AddDbContext<CommunityEventDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddScoped<Application.IntegrationEvents.IOutboxStore, OutboxStore>();
        services.AddScoped<Application.Features.Content.IContentStore, ContentStore>();
        services.AddScoped<NoticeStore>();
        services.AddScoped<Application.Features.Notices.INoticeStore>(sp => sp.GetRequiredService<NoticeStore>());
        services.AddScoped<Application.Features.Notices.INoticeRecipientStore>(sp => sp.GetRequiredService<NoticeStore>());
        services.AddScoped<Application.Features.Notices.INoticeDeliveryStore, AnnouncementDeliveryStore>();
        services.AddScoped<ArticleWorkspaceStore>();
        services.AddScoped<Application.Features.Content.IArticleFileStore>(sp => sp.GetRequiredService<ArticleWorkspaceStore>());
        services.AddScoped<Application.Features.Content.IArticleRevisionStore>(sp => sp.GetRequiredService<ArticleWorkspaceStore>());
        services.AddScoped<Application.Features.Content.IArticleReadStore>(sp => sp.GetRequiredService<ArticleWorkspaceStore>());
        services.AddScoped<Application.Features.Content.IArticleUploadMaintenanceStore>(sp => sp.GetRequiredService<ArticleWorkspaceStore>());
        services.AddScoped<SurveyStore>();
        services.AddScoped<Application.Features.Surveys.ISurveyStore>(sp => sp.GetRequiredService<SurveyStore>());
        services.AddScoped<Application.Features.Surveys.ISurveyResultStore>(sp => sp.GetRequiredService<SurveyStore>());
        services.AddScoped<VotingStore>();
        services.AddScoped<Application.Features.Voting.IVotingStore>(sp => sp.GetRequiredService<VotingStore>());
        services.AddScoped<Application.Features.Voting.IVotingBallotStore>(sp => sp.GetRequiredService<VotingStore>());
        services.AddScoped<Application.Features.Voting.IVotingResultStore>(sp => sp.GetRequiredService<VotingStore>());
        services.AddScoped<EventStore>();
        services.AddScoped<IEventStore>(sp => sp.GetRequiredService<EventStore>());
        services.AddScoped<IEventMutationStore>(sp => sp.GetRequiredService<EventStore>());
        services.AddScoped<IEventRegistrationStore>(sp => sp.GetRequiredService<EventStore>());
        services.AddScoped<IEventInboxStore>(sp => sp.GetRequiredService<EventStore>());
        services.AddScoped<Application.Features.CheckIn.ICheckInStore, CheckInStore>();
        services.AddScoped<Application.IntegrationEvents.ICommunityUnitOfWork>(sp => sp.GetRequiredService<CommunityEventDbContext>());
        services.AddScoped<BizConnect.CommunityEvent.Application.Features.Insights.IInsightsStore, Persistence.Stores.InsightsStore>();
        services.AddScoped<BizConnect.CommunityEvent.Application.Features.Insights.IEngagementSignalStore, Persistence.Stores.EngagementSignalStore>();
        services.AddScoped<BizConnect.CommunityEvent.Application.Features.PublicLanding.IPublicLandingStore, Persistence.Stores.PublicLandingStore>();
        return services.AddCommunityIntegrations();
    }
}

/// <summary>Clients of the other services and the workers that deliver integration messages.</summary>
internal static class IntegrationRegistration
{
    public static IServiceCollection AddCommunityIntegrations(this IServiceCollection services)
    {
        services.AddSingleton<NotificationBrokerPublisher>();
        services.AddHttpClient<CompanyMembershipClient>(http => http.Timeout = TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        services.AddHttpClient(nameof(CommunityParticipantNames), http => http.Timeout = TimeSpan.FromSeconds(10)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RemoveAllLoggers();
        services.AddScoped<CommunityParticipantNames>();
        services.AddScoped<IParticipantDirectory>(sp => sp.GetRequiredService<CommunityParticipantNames>());
        services.AddScoped<IEventParticipantBoundary>(sp => sp.GetRequiredService<CompanyMembershipClient>());
        services.AddScoped<IContentMembershipBoundary>(sp => sp.GetRequiredService<CompanyMembershipClient>());
        services.AddScoped<IVotingEligibilityProvider>(sp => sp.GetRequiredService<CompanyMembershipClient>());
        services.AddScoped<IVotingMembershipResolver>(sp => sp.GetRequiredService<CompanyMembershipClient>());
        services.AddHttpClient<CommunityPrivateClient>(http => http.Timeout = TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<ICommunityPackagePolicy, PlatformPackagePolicy>();
        services.AddScoped<IVotingFeatureGate, PlatformVotingClient>();
        services.AddScoped<IEventQuotaPolicy, PlatformEventQuotaClient>();
        services.AddSingleton<IVenueCodeKey, ConfiguredVenueCodeKey>();
        // "Event published" → in-app notifications for member Business Owners (Company lookup + Notification).
        services.AddHttpClient(nameof(EventAnnouncementClient), http => http.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization", "X-Community-Delivery-Credential"]);
        services.AddScoped<IEventAnnouncementClient, EventAnnouncementClient>();
        services.AddHostedService<EventAnnouncementWorker>();
        services.AddHttpClient(nameof(ArticleAnnouncementClient), http => http.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization", "X-Community-Delivery-Credential"]);
        services.AddScoped<IArticleAnnouncementClient, ArticleAnnouncementClient>();
        services.AddHostedService<ArticleAnnouncementWorker>();
        // Association notices: audience from Company (packages / expiring), in-app + push through Notification.
        services.AddHttpClient(nameof(NoticeAudienceDirectory), http => http.Timeout = TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<NoticeAudienceDirectory>();
        services.AddScoped<Application.Features.Notices.INoticeAudienceDirectory>(sp => sp.GetRequiredService<NoticeAudienceDirectory>());
        services.AddScoped<IMemberOwnerDirectory>(sp => sp.GetRequiredService<NoticeAudienceDirectory>());
        services.AddHttpClient(nameof(NoticeDeliveryClient), http => http.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["X-Community-Delivery-Credential"]);
        services.AddScoped<Application.Features.Notices.INoticeDeliveryClient, NoticeDeliveryClient>();
        services.AddHostedService<NoticeDeliveryWorker>();
        services.AddHostedService<ArticleUploadCleanupWorker>();
        services.AddHttpClient(nameof(SurveyAudienceDirectory), http => http.Timeout = TimeSpan.FromSeconds(5)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        services.AddHttpClient(nameof(SurveyAnnouncementClient), http => http.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["X-Community-Delivery-Credential"]);
        services.AddScoped<SurveyAudienceDirectory>();
        services.AddScoped<ISurveyAudiencePageReader>(sp => sp.GetRequiredService<SurveyAudienceDirectory>());
        services.AddScoped<ISurveyAudienceDirectory>(sp => sp.GetRequiredService<SurveyAudienceDirectory>());
        services.AddScoped<ISurveyAnnouncementClient, SurveyAnnouncementClient>();
        services.AddHostedService<SurveyLifecycleWorker>();
        // Paid events: fee price check before publishing, invoice per registration, confirmation once PAID (Billing).
        services.AddHttpClient(nameof(BillingEventFeeClient), http => http.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<BillingEventFeeClient>();
        services.AddScoped<IEventFeeConfigurationBoundary>(sp => sp.GetRequiredService<BillingEventFeeClient>().Configured ? sp.GetRequiredService<BillingEventFeeClient>() : new UnavailableEventBoundary());
        services.AddScoped<IEventPaymentCancellation>(sp => sp.GetRequiredService<BillingEventFeeClient>());
        services.AddScoped<IEventBillingClient>(sp => sp.GetRequiredService<BillingEventFeeClient>());
        services.AddScoped<IEventFeeOutcomeSender, ScopedEventFeeOutcomeSender>();
        services.AddScoped<ICommunityMaintenanceStore, CommunityMaintenanceStore>();
        services.AddScoped<ICommunityMaintenanceRunner, ScopedCommunityMaintenanceRunner>();
        services.AddScoped<IEventFeeInvoiceProvisioner, ImmediateEventFeeInvoiceProvisioner>();
        services.AddHostedService<EventFeeWorker>();
        services.AddHttpClient(nameof(LifecycleNotificationClient), http => http.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false }).RemoveAllLoggers();
        services.AddScoped<ILifecycleNotificationClient, LifecycleNotificationClient>();
        services.AddHostedService<CommunityLifecycleWorker>();
        return services;
    }
}
