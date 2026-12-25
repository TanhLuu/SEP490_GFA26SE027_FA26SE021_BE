using Microsoft.Extensions.DependencyInjection;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;

namespace BizConnect.IAM.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<PasswordPolicy>();
        services.AddScoped<AccountActions>();
        services.AddSingleton<LoginSecurityPolicy>();
        services.AddScoped<Features.Authentication.SessionActions>();
        services.AddScoped<Features.Authentication.SessionTokenIssuer>();
        services.AddScoped<Features.Mfa.MfaActions>();
        services.AddScoped<Features.Mfa.MfaResetActions>();
        services.AddScoped<Features.Authorization.ScopeRules>();
        services.AddScoped<Features.Authorization.RoleActions>();
        services.AddScoped<Abstractions.IScopedAuthorizationService, Features.Authorization.ScopedAuthorizationService>();
        services.AddScoped<Abstractions.ISystemRoleAssignmentService, Features.Authorization.SystemRoleAssignmentService>();
        services.AddScoped<Features.Staff.StaffDelegationValidator>();
        services.AddScoped<Features.Staff.StaffActions>();
        services.AddScoped<Features.Administration.AdminAccountActions>();
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(DependencyInjection).Assembly));
        return services;
    }
}
