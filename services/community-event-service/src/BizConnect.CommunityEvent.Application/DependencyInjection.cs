using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BizConnect.CommunityEvent.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(Security.PackageAccessBehavior<,>));
        services.TryAddScoped<Security.ICommunityPackagePolicy, Security.UnavailablePackagePolicy>();
        services.AddScoped<Security.ICommunityAccessAuthorizer, Security.CommunityAccessAuthorizer>();
        services.AddScoped<Content.ContentPreparation>();
        services.AddScoped<Content.ArticleWorkspaceService>();
        services.AddScoped<Surveys.SurveyAudienceValidation>();
        services.AddScoped<Surveys.SurveyAccess>();
        services.AddScoped<Voting.VotingAccess>();
        services.AddScoped<Events.EventAccess>();
        services.AddScoped<Events.EventDraftCreator>();
        services.TryAddScoped<External.IAiEventPlanningClient, External.UnavailableAiEventPlanningClient>();
        services.AddScoped<Events.EventFeeInboxProcessor>();
        services.AddScoped<CheckIn.AttendanceRecorder>();
        services.AddScoped<CheckIn.CheckInAccess>();
        services.TryAddSingleton<CheckIn.IVenueCodeKey, CheckIn.UnavailableVenueCodeKey>();
        services.TryAddScoped<Events.IEventParticipantBoundary, Events.UnavailableEventBoundary>();
        services.TryAddScoped<Events.IEventFeeConfigurationBoundary, Events.UnavailableEventBoundary>();
        services.TryAddScoped<Events.IEventPaymentCancellation, Events.UnavailableEventBoundary>();
        services.TryAddScoped<Voting.IVotingFeatureGate, Voting.UnavailableVotingBoundary>();
        services.TryAddScoped<Voting.IVotingEligibilityProvider, Voting.UnavailableVotingBoundary>();
        services.TryAddScoped<Voting.IVotingMembershipResolver, Voting.UnavailableVotingBoundary>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<Content.IContentMembershipBoundary, Content.UnavailableContentMembershipBoundary>();
        return services;
    }
}

