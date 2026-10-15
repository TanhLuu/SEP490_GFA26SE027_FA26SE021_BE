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
        services.AddHttpClient<CommunityPrivateClient>(http => http.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<BizConnect.CommunityEvent.Application.Security.ICommunityPackagePolicy, PlatformPackagePolicy>();
        services.AddScoped<IVotingFeatureGate, PlatformVotingClient>();
        services.AddScoped<IEventQuotaPolicy, PlatformEventQuotaClient>();
        services.AddSingleton<BizConnect.CommunityEvent.Application.CheckIn.IVenueCodeKey, ConfiguredVenueCodeKey>();
        services.AddHttpClient<AiEventPlanningClient>(http => http.Timeout = TimeSpan.FromSeconds(60))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["Authorization", "Idempotency-Key"]);
        services.AddScoped<IAiEventPlanningClient>(sp => sp.GetRequiredService<AiEventPlanningClient>());
        // "Event published" → in-app notifications for member Business Owners (Company lookup + Notification).
        services.AddHttpClient(nameof(EventAnnouncementDispatcher), http => http.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["Authorization", "X-Community-Delivery-Credential"]);
        services.AddScoped<EventAnnouncementDispatcher>();
        services.AddHostedService<EventAnnouncementWorker>();
        // Paid events: fee price check before publishing, invoice per registration, confirmation once PAID (Billing).
        services.AddHttpClient(nameof(BillingEventFeeClient), http => http.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<BillingEventFeeClient>();
        services.AddScoped<IEventFeeConfigurationBoundary>(sp => sp.GetRequiredService<BillingEventFeeClient>().Configured
            ? sp.GetRequiredService<BillingEventFeeClient>() : new UnavailableEventBoundary());
        services.AddScoped<EventFeeDispatcher>();
        services.AddHostedService<EventFeeWorker>();
        return services;
    }
}
