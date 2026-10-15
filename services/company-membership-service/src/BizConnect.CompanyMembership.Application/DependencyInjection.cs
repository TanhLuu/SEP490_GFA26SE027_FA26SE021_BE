using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CompanyMembership.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<Business.RegistrationService>();
        services.AddScoped<Business.CompanyProfileService>();
        services.AddScoped<Business.MembershipCatalogService>();
        services.AddScoped<Business.MembershipBenefitService>();
        services.AddScoped<Business.AssociationKnowledgeService>();
        services.AddScoped<Business.MembershipDisplayReader>();
        services.AddScoped<Business.MembershipApplicationService>();
        services.AddScoped<Business.MembershipInvitationService>();
        services.AddScoped<Business.MembershipApprovalService>();
        services.AddScoped<Business.MembershipPackageService>();
        services.AddScoped<Business.BillingInvoiceStatusHandler>();
        services.AddScoped<Business.MembershipLifecycleService>();
        services.AddScoped<Business.MembershipMetadataService>();
        services.AddScoped<Business.MemberOfferService>();
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(DependencyInjection).Assembly));
        return services;
    }
}
