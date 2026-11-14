using Microsoft.Extensions.DependencyInjection;

using BizConnect.CompanyMembership.Application.Behaviors;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.Features.Verification;
using MediatR;
namespace BizConnect.CompanyMembership.Application;
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));
        services.AddScoped<Features.AiAssistantAccount.AiAssistantAccountReaderActions>();
        services.AddScoped<Features.Knowledge.AssociationKnowledgeActions>();
        services.AddScoped<Features.MembershipBilling.BillingInvoiceIssuedHandlerActions>();
        services.AddScoped<Features.MembershipBilling.BillingInvoiceStatusHandlerActions>();
        services.AddScoped<Features.Companies.CompanyProfileActions>();
        services.AddScoped<Features.Companies.CompanyLogo>();
        services.AddScoped<Features.Companies.CompanySuspensionActions>();
        services.AddScoped<Features.Verification.CompanyVerificationActions>();
        services.AddScoped<Features.Documents.DocumentTypeCatalogActions>();
        services.AddScoped<Features.Industries.IndustryCatalogActions>();
        services.AddScoped<Features.MemberProfiles.MemberProfileActions>();
        services.AddScoped<Features.MembershipAllowances.MembershipAllowanceActions>();
        services.AddScoped<Features.Applications.MembershipApplicationActions>();
        services.AddScoped<Features.Applications.MembershipApprovalActions>();
        services.AddScoped<Features.MembershipCatalog.MembershipCatalogActions>();
        services.AddScoped<Features.Memberships.MembershipDisplayReaderActions>();
        services.AddScoped<Features.MembershipInvitations.MembershipInvitationActions>();
        services.AddScoped<Features.Memberships.MembershipLeaveActions>();
        services.AddScoped<Features.Memberships.MembershipLifecycleActions>();
        services.AddScoped<Features.MembershipPackages.MembershipPackageActions>();
        services.AddScoped<Features.MembershipPromotions.MembershipPromotionActions>();
        services.AddScoped<Features.MembershipQuota.MembershipQuotaGuardActions>();
        services.AddScoped<Features.MembershipReminders.MembershipReminderActions>();
        services.AddScoped<Features.Registrations.RegistrationActions>();
        services.AddTransient(typeof(MediatR.IPipelineBehavior<, >), typeof(Behaviors.TenantOperationalBehavior<, >));
        services.AddTransient(typeof(MediatR.IPipelineBehavior<, >), typeof(Behaviors.AdminActivityBehavior<, >));
        return services;
    }
}
