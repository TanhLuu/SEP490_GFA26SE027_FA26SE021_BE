using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.CompanyMembership.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<Business.RegistrationService>();
        services.AddScoped<Business.CompanyProfileService>();
        services.AddScoped<Business.CompanySuspensionService>();
        services.AddScoped<Business.CompanyVerificationService>();
        services.AddScoped<Business.MembershipCatalogService>();
        services.AddScoped<Business.MembershipAllowanceService>();
        services.AddScoped<Business.AssociationKnowledgeService>();
        services.AddScoped<Business.MembershipDisplayReader>();
        services.AddScoped<Business.MembershipApplicationService>();
        services.AddScoped<Business.MembershipInvitationService>();
        services.AddScoped<Business.MembershipApprovalService>();
        services.AddScoped<Business.MembershipPackageService>();
        services.AddScoped<Business.MembershipReminderService>();
        services.AddScoped<Business.BillingInvoiceStatusHandler>();
        services.AddScoped<Business.BillingInvoiceIssuedHandler>();
        services.AddScoped<Business.MembershipLifecycleService>();
        services.AddScoped<Business.MembershipLeaveService>();
        services.AddScoped<Business.IndustryCatalogService>();
        services.AddScoped<Business.DocumentTypeCatalogService>();
        services.AddScoped<Business.MemberProfileService>();
        services.AddScoped<Business.MembershipPromotionService>();
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(DependencyInjection).Assembly));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(Business.TenantOperationalBehavior<,>));
        return services;
    }
}
