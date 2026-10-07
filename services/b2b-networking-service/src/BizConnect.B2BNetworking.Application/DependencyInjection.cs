using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.B2BNetworking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(options => options.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddScoped<BusinessNeeds.BusinessNeedMutations>();
        services.AddScoped<Opportunities.OpportunityMutations>();
        services.AddScoped<Opportunities.IAssociationOpportunityAccess, Opportunities.DeferredAssociationOpportunityAccess>();
        services.AddScoped<Networking.NetworkingMutations>();
        services.AddScoped<Networking.ConnectionContextValidator>();
        services.AddScoped<Networking.IAssociationIntroductionAccess, Networking.DeferredAssociationIntroductionAccess>();
        services.AddScoped<Networking.IMemberReferralFeatureGate, Networking.DeferredMemberReferralFeatureGate>();
        services.AddScoped<Networking.IEventConnectionVerifier, Networking.DeferredEventConnectionVerifier>();
        return services;
    }
}

