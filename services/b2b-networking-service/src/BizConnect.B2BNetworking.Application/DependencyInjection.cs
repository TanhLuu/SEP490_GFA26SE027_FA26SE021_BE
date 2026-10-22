using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.B2BNetworking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(CompanyAuthorityBehavior<,>));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(B2BPackageBehavior<,>));
        services.AddScoped<BusinessNeeds.BusinessNeedMutations>();
        services.AddScoped<Catalog.CatalogMutations>();
        services.AddScoped<BusinessNeeds.MeasurementUnitCatalog>();
        services.AddScoped<BusinessNeeds.BusinessPostPolicyService>();
        services.AddScoped<Networking.NetworkingMutations>();
        services.AddScoped<Networking.ConnectionContextValidator>();
        services.AddScoped<Networking.IMemberReferralFeatureGate, Networking.DeferredMemberReferralFeatureGate>();
        services.AddScoped<Networking.IEventConnectionVerifier, Networking.DeferredEventConnectionVerifier>();
        services.AddScoped<Messaging.MessagingMutations>();
        services.AddScoped<Meetings.MeetingMutations>();
        services.AddScoped<BusinessCards.BusinessCardResolver>();
        services.AddScoped<Matching.MatchingContextBuilder>();
        services.AddScoped<Matching.MatchingWorkflow>();
        services.AddScoped<Recommendations.RecommendationReader>();
        services.AddScoped<Recommendations.RecommendationRefresher>();
        services.AddScoped<Recommendations.RecommendationMaintenance>();
        services.AddScoped<Meetings.IMeetingParticipantVerifier, Meetings.DeferredMeetingParticipantVerifier>();
        services.AddScoped<Messaging.RealtimeConversationAccess>();
        return services;
    }
}

