using BizConnect.Caching;
using BizConnect.Tenancy;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Microsoft.AspNetCore.DataProtection;

namespace BizConnect.B2BNetworking.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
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
        services.AddSingleton(new Application.Networking.NetworkingOptions(retryCooldown));
        var cardKeys = services.AddDataProtection().SetApplicationName("BizConnect.B2BNetworking");
        if (configuration["BusinessCards:DataProtectionKeysPath"] is { Length: > 0 } cardKeyPath)
            cardKeys.PersistKeysToFileSystem(new DirectoryInfo(cardKeyPath));
        services.AddSingleton<Application.BusinessCards.IBusinessCardShareTokens, Integration.BusinessCardShareTokens>();
        services.AddHttpClient<Application.BusinessCards.IBusinessCardOwnerProfile, Integration.BusinessCardOwnerProfile>(client =>
            { client.Timeout = TimeSpan.FromSeconds(10); client.MaxResponseContentBufferSize = 65536; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<IProjectionRepository, ProjectionRepository>();
        services.AddScoped<IIntegrationEventProcessor, IntegrationEventProcessor>();
        services.AddScoped<ICompanyDirectoryRepository, CompanyDirectoryRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<Application.Catalog.ICompanyCatalogStore, CompanyCatalogStore>();
        services.AddScoped<Application.BusinessNeeds.IBusinessNeedRepository, BusinessNeedRepository>();
        services.AddScoped<Application.BusinessNeeds.IMeasurementUnitRepository, MeasurementUnitRepository>();
        services.AddScoped<Application.BusinessNeeds.IBusinessPostPolicyRepository, BusinessPostPolicyRepository>();
        services.AddScoped<Application.BusinessNeeds.IBusinessNeedUnitOfWork, BusinessNeedUnitOfWork>();
        services.AddScoped<Application.BusinessNeeds.ISavedPostRepository, SavedPostRepository>();
        services.AddScoped<Application.BusinessNeeds.IRecommendedPostRepository, RecommendedPostRepository>();
        services.AddScoped<Application.Networking.INetworkingRepository, NetworkingRepository>();
        services.AddScoped<Application.Networking.INetworkingUnitOfWork, NetworkingUnitOfWork>();
        services.AddScoped<Application.Messaging.IMessagingRepository, MessagingRepository>();
        services.AddScoped<Application.Messaging.IMessagingUnitOfWork, MessagingUnitOfWork>();
        services.AddScoped<Application.Meetings.IMeetingRepository, MeetingRepository>();
        services.AddScoped<Application.Meetings.IMeetingUnitOfWork, MeetingUnitOfWork>();
        services.AddScoped<Application.BusinessCards.IBusinessCardRepository, BusinessCardRepository>();
        services.AddScoped<Application.BusinessCards.IBusinessCardUnitOfWork, BusinessCardUnitOfWork>();
        services.AddScoped<Application.Matching.IMatchingContextRepository, MatchingContextRepository>();
        services.AddSingleton<Matching.IAiCandidateSyncStore, Matching.DbAiCandidateSyncStore>();
        services.AddHttpClient<Application.Matching.IB2BMatchingAiClient, Matching.AiB2BMatchingClient>(client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        var matchingLimits = configuration.GetSection("Matching").Get<Application.Matching.MatchingLimits>() ?? new();
        matchingLimits.Validate();
        services.AddSingleton(matchingLimits);
        services.AddScoped<Application.Recommendations.IRecommendationRepository, RecommendationRepository>();
        services.AddScoped<Application.Recommendations.IRecommendationNotifier, Realtime.SignalRRecommendationNotifier>();
        var recommendationOptions = configuration.GetSection("PartnerRecommendations").Get<Application.Recommendations.RecommendationRefreshOptions>() ?? new();
        recommendationOptions.Validate();
        services.AddSingleton(recommendationOptions);
        if (recommendationOptions.Enabled) services.AddHostedService<Matching.PartnerRecommendationWorker>();
        var messagingLimits = configuration.GetSection("Messaging").Get<Application.Messaging.MessagingLimits>() ?? new();
        messagingLimits.Validate();
        services.AddSingleton(messagingLimits);
        services.AddScoped<Application.Messaging.IPrivateMessageAttachmentStore, Messaging.PrivateMessageAttachmentStore>();
        services.AddSignalR(options => { options.EnableDetailedErrors = false; options.MaximumReceiveMessageSize = 4096; });
        services.AddScoped<Application.Messaging.IRealtimeMessagePublisher, Realtime.SignalRMessagePublisher>();
        services.AddScoped<Application.Messaging.IRealtimeDeliveryDiagnostics, Realtime.RealtimeDeliveryDiagnostics>();
        services.AddHealthChecks().AddCheck<DatabaseReadinessCheck>("b2b_database", tags: ["ready"]);
        services.AddHttpClient<Integration.PrivateAuthorityClient>(client => client.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<ICompanyAuthority, Integration.CompanyAuthority>();
        services.AddScoped<IB2BPackageAccess, Integration.B2BPackageAccess>();
        services.AddScoped<Application.Meetings.IMeetingParticipantVerifier, Integration.MeetingParticipantVerifier>();
        services.AddScoped<Application.Meetings.ICompanyRepresentativeDirectory, Integration.CompanyRepresentativeDirectory>();
        services.AddHttpClient<Integration.B2BNotificationSender>(client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<Integration.B2BNotificationDispatcher>();
        if (!string.IsNullOrWhiteSpace(configuration["NotificationInApp:BaseUrl"]))
            services.AddHostedService<Integration.B2BNotificationWorker>();
        services.AddScoped<Application.Networking.IMemberReferralFeatureGate, Integration.MemberReferralFeatureGate>();
        services.AddHttpClient<Application.MembershipBenefits.IMemberBenefitBoundary, Integration.MemberBenefitClient>(client =>
            { client.Timeout = TimeSpan.FromSeconds(10); client.MaxResponseContentBufferSize = 65536; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddScoped<Application.MembershipBenefits.MemberBenefitGate>();
        services.AddScoped<Integration.B2BLifecycleMaintenance>();
        services.AddHostedService<Integration.B2BLifecycleWorker>();
        services.AddSingleton<Application.MembershipBenefits.IMemberBenefitReleaseQueue, Integration.MemberBenefitReleaseQueue>();
        services.AddHostedService<Integration.MemberBenefitReleaseWorker>();
        services.AddHostedService<Integration.MemberBenefitBaselineWorker>();
        services.AddScoped<BizConnect.B2BNetworking.Application.Insights.IInsightsReader,Persistence.InsightsReader>();
        services.AddScoped<BizConnect.B2BNetworking.Application.Insights.IEngagementSignalReader,Persistence.EngagementSignalReader>();
        return services;
    }
}

