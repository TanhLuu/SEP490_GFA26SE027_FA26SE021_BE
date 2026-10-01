using System.Text;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Abstractions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.PlatformTenant.API.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddPlatformTenantAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection(JwtOptions.SectionName);
        var jwt = section.Get<JwtOptions>()
            ?? throw new InvalidOperationException("JWT configuration is required.");

        Validate(jwt);

        services.Configure<JwtOptions>(section);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentAccount, HttpContextCurrentAccount>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keep IAM claim names intact instead of applying Microsoft's inbound claim mapping.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidAlgorithms = [jwt.SigningAlgorithm],
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    RoleClaimType = jwt.RoleClaim,
                    NameClaimType = jwt.AccountIdClaim
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(
                AuthorizationPolicies.Authenticated,
                policy => policy.RequireAuthenticatedUser());
            options.AddPolicy(
                AuthorizationPolicies.SuperAdminOnly,
                policy => policy
                    .RequireAuthenticatedUser()
                    .RequireRole(jwt.SuperAdminRole));
            options.AddPolicy(
                AuthorizationPolicies.TenantScopedOperator,
                policy => policy
                    .RequireAuthenticatedUser()
                    .RequireRole(jwt.SuperAdminRole, "ASSOCIATION_ADMIN"));
        });

        return services;
    }

    private static void Validate(JwtOptions jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt.Issuer)
            || string.IsNullOrWhiteSpace(jwt.Audience)
            || string.IsNullOrWhiteSpace(jwt.SigningKey)
            || Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32
            || string.IsNullOrWhiteSpace(jwt.SigningAlgorithm)
            || string.IsNullOrWhiteSpace(jwt.AccountIdClaim)
            || string.IsNullOrWhiteSpace(jwt.RoleClaim)
            || string.IsNullOrWhiteSpace(jwt.PermissionClaim)
            || string.IsNullOrWhiteSpace(jwt.TenantIdClaim)
            || string.IsNullOrWhiteSpace(jwt.SuperAdminRole))
        {
            throw new InvalidOperationException(
                "Jwt issuer, audience, signing key (at least 32 bytes), algorithm and claim mappings must be configured.");
        }
    }
}
