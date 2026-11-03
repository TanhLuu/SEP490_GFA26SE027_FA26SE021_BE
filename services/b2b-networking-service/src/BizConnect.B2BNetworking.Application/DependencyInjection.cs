using BizConnect.B2BNetworking.Application.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.B2BNetworking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(CompanyAuthorityBehavior<,>));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(B2BPackageBehavior<,>));
        services.AddScoped<Features.BusinessNeeds.BusinessNeedActions>();
        services.AddScoped<Features.BusinessNeeds.MeasurementUnitCatalog>();
        services.AddScoped<Features.Networking.NetworkingActions>();
        services.AddScoped<Features.Networking.ConnectionContextValidator>();
        services.AddScoped<Features.Networking.IMemberReferralFeatureGate, Features.Networking.DeferredMemberReferralFeatureGate>();
        services.AddScoped<Features.Networking.IEventConnectionVerifier, Features.Networking.DeferredEventConnectionVerifier>();
        services.AddScoped<Features.Messaging.MessagingActions>();
        services.AddScoped<Features.Meetings.MeetingActions>();
        services.AddScoped<Features.BusinessCards.BusinessCardResolver>();
        services.AddScoped<Features.Matching.MatchingContextBuilder>();
        services.AddScoped<Features.Matching.MatchingActions>();
        services.AddScoped<Features.Recommendations.RecommendationActions>();
        services.AddScoped<Features.Meetings.IMeetingParticipantVerifier, Features.Meetings.DeferredMeetingParticipantVerifier>();
        services.AddScoped<Features.Messaging.RealtimeConversationAccess>();
        return services;
    }
}

