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
        services.AddScoped<Opportunities.OpportunityMutations>();
        services.AddScoped<Opportunities.IAssociationOpportunityAccess, Opportunities.AssociationOpportunityAccess>();
        services.AddScoped<Networking.NetworkingMutations>();
        services.AddScoped<Networking.ConnectionContextValidator>();
        services.AddScoped<Networking.IAssociationIntroductionAccess, Networking.AssociationIntroductionAccess>();
        services.AddScoped<Networking.IMemberReferralFeatureGate, Networking.DeferredMemberReferralFeatureGate>();
        services.AddScoped<Networking.IEventConnectionVerifier, Networking.DeferredEventConnectionVerifier>();
        services.AddScoped<Messaging.MessagingMutations>();
        services.AddScoped<Meetings.MeetingMutations>();
        services.AddScoped<BusinessCards.BusinessCardResolver>();
        services.AddScoped<Matching.MatchingContextBuilder>();
        services.AddScoped<Matching.MatchingWorkflow>();
        services.AddScoped<Meetings.IMeetingParticipantVerifier, Meetings.DeferredMeetingParticipantVerifier>();
        services.AddScoped<Messaging.RealtimeConversationAccess>();
        services.AddScoped<Messaging.IPrivateMessageAttachmentStore, Messaging.DeferredPrivateMessageAttachmentStore>();
        return services;
    }
}

