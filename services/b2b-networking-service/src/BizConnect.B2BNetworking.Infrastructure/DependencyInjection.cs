using Microsoft.Extensions.Hosting;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Seeding;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.Persistence;
using BizConnect.Caching;
using BizConnect.Tenancy;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using BizConnect.B2BNetworking.Infrastructure.External;
using BizConnect.B2BNetworking.Infrastructure.Messaging;
using BizConnect.B2BNetworking.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOwnedDatabase<B2BNetworkingDbContext>(options => new B2BNetworkingDbContext(options));
        services.AddHostedService<B2BNetworkingSeedStartup>();
        services.AddIntegrationRetention<B2BNetworkingDbContext>(configuration);
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        if (new NpgsqlConnectionStringBuilder(connectionString).Database != "b2b_networking_db")
            throw new InvalidOperationException("B2B must use its exclusively owned b2b_networking_db.");
        services.AddTenantSession();
        services.AddDbContext<B2BNetworkingDbContext>((sp, options) =>
            options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp));
        services.AddSingleton<IClock, SystemClock>();
        var retryCooldown = configuration.GetValue<int?>("Networking:RetryCooldownSeconds") ?? 86400;
        if (retryCooldown is < 1 or > 604800) throw new InvalidOperationException("Networking retry cooldown must be between 1 and 604800 seconds.");
        services.AddSingleton(new Application.Features.Networking.NetworkingOptions(retryCooldown));
        services.AddHttpClient<Application.Features.BusinessCards.IBusinessCardOwnerProfile, BusinessCardOwnerProfile>(client =>
            { client.Timeout = TimeSpan.FromSeconds(10); client.MaxResponseContentBufferSize = 65536; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddHttpClient<Application.Features.BusinessCards.IBusinessCardProfiles, BusinessCardProfiles>(client =>
            { client.Timeout = TimeSpan.FromSeconds(10); client.MaxResponseContentBufferSize = 262144; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<IProjectionStore, ProjectionStore>();
        services.AddScoped<IIntegrationEventProcessor, IntegrationEventProcessor>();
        services.AddScoped<ICompanyDirectoryStore, CompanyDirectoryStore>();
        services.AddScoped<IOutboxStore, OutboxStore>();
        services.AddScoped<IAdminActivityLog, AdminActivityLog>();
        services.AddScoped<Application.Features.BusinessNeeds.IBusinessNeedStore, BusinessNeedStore>();
        services.AddScoped<Application.Features.MeasurementUnits.IMeasurementUnitStore, MeasurementUnitStore>();
        services.AddScoped<Application.Features.ProductCategories.IProductCategoryStore, ProductCategoryStore>();
        services.AddScoped<Application.Features.BusinessNeeds.IBusinessNeedUnitOfWork, BusinessNeedUnitOfWork>();
        services.AddScoped<Application.Features.BusinessNeeds.IRecommendedPostStore, RecommendedPostStore>();
        services.AddScoped<Application.Features.Networking.INetworkingStore, NetworkingStore>();
        services.AddScoped<Application.Features.Networking.INetworkingUnitOfWork, NetworkingUnitOfWork>();
        services.AddScoped<Application.Features.Messaging.IMessagingStore, MessagingStore>();
        services.AddScoped<Application.Features.Messaging.IMessagingUnitOfWork, MessagingUnitOfWork>();
        services.AddScoped<Application.Features.Meetings.IMeetingStore, MeetingStore>();
        services.AddScoped<Application.Features.Meetings.IMeetingUnitOfWork, MeetingUnitOfWork>();
        services.AddScoped<Application.Features.Matching.IMatchingContextStore, MatchingContextStore>();
        services.AddSingleton<IAiCandidateSyncStore, DbAiCandidateSyncStore>();
        // Replaces the per-process pause registered by the Application layer: all instances share it through Redis.
        services.AddSingleton<Application.Features.Matching.IMatchingAvailability, SharedMatchingAvailability>();
        var matchingLimits = configuration.GetSection("Matching").Get<Application.Features.Matching.MatchingLimits>() ?? new();
        matchingLimits.Validate();
        services.AddSingleton(matchingLimits);
        services.AddHttpClient<Application.Features.Matching.IB2BMatchingAiClient, AiB2BMatchingClient>(client =>
                client.Timeout = TimeSpan.FromSeconds(matchingLimits.TimeoutSeconds))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<Application.Features.Recommendations.IRecommendationStore, RecommendationStore>();
        services.AddScoped<Application.Features.Recommendations.IRecommendationNotifier, SignalRRecommendationNotifier>();
        var recommendationOptions = configuration.GetSection("PartnerRecommendations").Get<Application.Features.Recommendations.RecommendationRefreshOptions>() ?? new();
        recommendationOptions.Validate();
        services.AddSingleton(recommendationOptions);
        if (recommendationOptions.Enabled) services.AddHostedService<PartnerRecommendationWorker>();
        var messagingLimits = configuration.GetSection("Messaging").Get<Application.Features.Messaging.MessagingLimits>() ?? new();
        messagingLimits.Validate();
        services.AddSingleton(messagingLimits);
        services.AddScoped<Application.Features.Messaging.IPrivateMessageAttachmentStore, PrivateMessageAttachmentStore>();
        services.AddSignalR(options => { options.EnableDetailedErrors = false; options.MaximumReceiveMessageSize = 4096; });
        services.AddScoped<Application.Features.Messaging.IRealtimeMessagePublisher, SignalRMessagePublisher>();
        services.AddScoped<Application.Features.Messaging.IRealtimeDeliveryDiagnostics, RealtimeDeliveryDiagnostics>();
        services.AddHealthChecks().AddCheck<DatabaseReadinessCheck>("b2b_database", tags: ["ready"]);
        services.AddHttpClient<PrivateAuthorityClient>(client => client.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<ICompanyAuthority, CompanyAuthority>();
        services.AddSingleton<CompanyDirectoryReader>();
        services.AddScoped<IB2BPackageAccess, B2BPackageAccess>();
        services.AddScoped<Application.Features.Meetings.IMeetingParticipantVerifier, MeetingParticipantVerifier>();
        services.AddScoped<Application.Features.Meetings.ICompanyRepresentativeDirectory, CompanyRepresentativeDirectory>();
        services.AddHttpClient<B2BNotificationSender>(client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<B2BNotificationDispatcher>();
        if (!string.IsNullOrWhiteSpace(configuration["NotificationInApp:BaseUrl"]))
            services.AddHostedService<B2BNotificationWorker>();
        services.AddScoped<Application.Features.Networking.IMemberReferralFeatureGate, MemberReferralFeatureGate>();
        services.AddHttpClient<Application.Features.MembershipBenefits.IMemberBenefitBoundary, MemberBenefitClient>(client =>
            { client.Timeout = TimeSpan.FromSeconds(10); client.MaxResponseContentBufferSize = 65536; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<Application.Features.MembershipBenefits.MemberBenefitGate>();
        services.AddScoped<B2BLifecycleMaintenance>();
        services.AddHostedService<B2BLifecycleWorker>();
        services.AddSingleton<Application.Features.MembershipBenefits.IMemberBenefitReleaseQueue, MemberBenefitReleaseQueue>();
        services.AddHostedService<MemberBenefitReleaseWorker>();
        services.AddHostedService<MemberBenefitBaselineWorker>();
        services.AddScoped<BizConnect.B2BNetworking.Application.Features.Insights.IInsightsReader,InsightsReader>();
        services.AddScoped<BizConnect.B2BNetworking.Application.Features.Insights.IEngagementSignalReader,EngagementSignalReader>();
        services.AddScoped<BizConnect.B2BNetworking.Application.Features.Insights.IMemberTradeOpportunityReader,MemberTradeOpportunityReader>();
        services.AddScoped<B2BNetworkingSeed>();
        return services;
    }
}

