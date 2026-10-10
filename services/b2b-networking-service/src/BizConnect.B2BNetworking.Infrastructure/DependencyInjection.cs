using BizConnect.B2BNetworking.Infrastructure.Persistence;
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
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        if (new NpgsqlConnectionStringBuilder(connectionString).Database != "b2b_networking_db")
            throw new InvalidOperationException("B2B must use its exclusively owned b2b_networking_db.");
        services.AddDbContext<B2BNetworkingDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IProjectionRepository, ProjectionRepository>();
        services.AddScoped<IIntegrationEventProcessor, IntegrationEventProcessor>();
        services.AddScoped<ICompanyDirectoryRepository, CompanyDirectoryRepository>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<Application.BusinessNeeds.IBusinessNeedRepository, BusinessNeedRepository>();
        services.AddScoped<Application.BusinessNeeds.IBusinessNeedUnitOfWork, BusinessNeedUnitOfWork>();
        services.AddScoped<Application.Opportunities.IOpportunityRepository, OpportunityRepository>();
        services.AddScoped<Application.Opportunities.IOpportunityUnitOfWork, OpportunityUnitOfWork>();
        services.AddScoped<Application.Networking.INetworkingRepository, NetworkingRepository>();
        services.AddScoped<Application.Networking.INetworkingUnitOfWork, NetworkingUnitOfWork>();
        services.AddScoped<Application.Messaging.IMessagingRepository, MessagingRepository>();
        services.AddScoped<Application.Messaging.IMessagingUnitOfWork, MessagingUnitOfWork>();
        services.AddScoped<Application.Meetings.IMeetingRepository, MeetingRepository>();
        services.AddScoped<Application.Meetings.IMeetingUnitOfWork, MeetingUnitOfWork>();
        services.AddScoped<Application.Outcomes.IOutcomeRepository, OutcomeRepository>();
        services.AddScoped<Application.Outcomes.IOutcomeUnitOfWork, OutcomeAndCardUnitOfWork>();
        services.AddScoped<Application.BusinessCards.IBusinessCardRepository, BusinessCardRepository>();
        services.AddScoped<Application.BusinessCards.IBusinessCardUnitOfWork, OutcomeAndCardUnitOfWork>();
        services.AddScoped<Application.Matching.IMatchingContextRepository, MatchingContextRepository>();
        services.AddScoped<Application.Matching.IB2BMatchingAiClient, Matching.DeferredB2BMatchingAiClient>();
        var matchingLimits = configuration.GetSection("Matching").Get<Application.Matching.MatchingLimits>() ?? new();
        matchingLimits.Validate();
        services.AddSingleton(matchingLimits);
        var messagingLimits = configuration.GetSection("Messaging").Get<Application.Messaging.MessagingLimits>() ?? new();
        messagingLimits.Validate();
        services.AddSingleton(messagingLimits);
        services.AddSignalR(options => { options.EnableDetailedErrors = false; options.MaximumReceiveMessageSize = 4096; });
        services.AddScoped<Application.Messaging.IRealtimeMessagePublisher, Realtime.SignalRMessagePublisher>();
        services.AddScoped<Application.Messaging.IRealtimeDeliveryDiagnostics, Realtime.RealtimeDeliveryDiagnostics>();
        services.AddHealthChecks().AddCheck<DatabaseReadinessCheck>("b2b_database", tags: ["ready"]);
        services.AddHttpClient<Integration.PrivateAuthorityClient>(client => client.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<ICompanyAuthority, Integration.CompanyAuthority>();
        services.AddScoped<IB2BPackageAccess, Integration.B2BPackageAccess>();
        services.AddScoped<Application.Meetings.IMeetingParticipantVerifier, Integration.MeetingParticipantVerifier>();
        services.AddScoped<Application.Networking.IMemberReferralFeatureGate, Integration.MemberReferralFeatureGate>();
        services.AddScoped<BizConnect.B2BNetworking.Application.Insights.IInsightsReader,Persistence.InsightsReader>();
        return services;
    }
}

