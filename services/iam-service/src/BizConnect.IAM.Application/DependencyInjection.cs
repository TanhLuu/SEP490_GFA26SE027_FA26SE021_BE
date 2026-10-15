using Microsoft.Extensions.DependencyInjection;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;

namespace BizConnect.IAM.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<PasswordPolicy>();
        services.AddScoped<AccountLifecycleService>();
        services.AddSingleton<LoginSecurityPolicy>();
        services.AddScoped<Features.Authentication.AuthenticationService>();
        services.AddScoped<Features.Authentication.InitialPasswordService>();
        services.AddScoped<Features.Authentication.SessionTokenIssuer>();
        services.AddScoped<Features.Mfa.MfaService>();
        services.AddScoped<Features.Authorization.ScopeRules>();
        services.AddScoped<Features.Authorization.RoleManagementService>();
        services.AddScoped<Abstractions.IScopedAuthorizationService, Features.Authorization.ScopedAuthorizationService>();
        services.AddScoped<Abstractions.ISystemRoleAssignmentService, Features.Authorization.SystemRoleAssignmentService>();
        services.AddScoped<Features.Staff.StaffDelegationValidator>();
        services.AddScoped<Features.Staff.StaffAccountService>();
        services.AddScoped<Features.Administration.AccountAdministrationService>();
        services.AddScoped<Features.Administration.SuperAdminBootstrapService>();
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(DependencyInjection).Assembly));
        return services;
    }
}
