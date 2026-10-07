using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.External;
using BizConnect.CommunityEvent.Application.Voting;

namespace BizConnect.CommunityEvent.API.Integration;

public static class IntegrationRegistration
{
    public static IServiceCollection AddCommunityIntegrations(this IServiceCollection services)
    {
        services.AddHttpClient<CompanyMembershipClient>(http => http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<IEventParticipantBoundary>(sp => sp.GetRequiredService<CompanyMembershipClient>());
        services.AddScoped<IContentMembershipBoundary>(sp => sp.GetRequiredService<CompanyMembershipClient>());
        services.AddScoped<IVotingEligibilityProvider>(sp => sp.GetRequiredService<CompanyMembershipClient>());
        services.AddScoped<IVotingMembershipResolver>(sp => sp.GetRequiredService<CompanyMembershipClient>());
        // IVotingFeatureGate remains fail-closed. No suitable Platform voting lookup exists for BO participants.
        services.AddHttpClient<AiEventPlanningClient>(http => http.Timeout = TimeSpan.FromSeconds(60))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["Authorization", "Idempotency-Key"]);
        services.AddScoped<IAiEventPlanningClient>(sp => sp.GetRequiredService<AiEventPlanningClient>());
        return services;
    }
}
