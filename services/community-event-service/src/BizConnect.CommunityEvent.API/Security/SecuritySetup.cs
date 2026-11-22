using System.Security.Claims;
using BizConnect.CommunityEvent.Application.Common;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.CommunityEvent.API.Security;
public static class SecuritySetup
{
    public static IServiceCollection AddSecurity(this IServiceCollection services, IConfiguration config)
    {
        services.AddIamAuthentication(config);
        services.AddAuthorization(options => options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentActor>(sp => new ClaimsCurrentActor(sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.User ?? new ClaimsPrincipal()));
        return services;
    }
}
