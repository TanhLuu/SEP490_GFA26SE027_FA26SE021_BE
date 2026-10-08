using System.Text;
using System.Security.Claims;
using BizConnect.B2BNetworking.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.B2BNetworking.API.Security;

public sealed class ActorContractOptions
{
    public bool Verified { get; set; }
    public string AccountIdClaim { get; set; } = "";
    public string RoleClaim { get; set; } = "";
    public string ScopeTypeClaim { get; set; } = "";
    public string TenantIdClaim { get; set; } = "";
    public string CompanyIdClaim { get; set; } = "";
    public string PermissionClaim { get; set; } = "";
}

public static class AuthenticationSetup
{
    public static IServiceCollection AddTrustedAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var enabled = configuration.GetValue<bool>("Jwt:Enabled");
        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        var authority = configuration["Jwt:Authority"];
        var key = configuration["Jwt:SigningKey"];
        if (enabled && (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
            (string.IsNullOrWhiteSpace(authority) && (key is null || Encoding.UTF8.GetByteCount(key) < 32))))
            throw new InvalidOperationException("JWT issuer, audience and trusted signing configuration are required.");
        var contract = configuration.GetSection("ActorContract").Get<ActorContractOptions>() ?? new ActorContractOptions();
        if (contract.Verified && (!enabled || new[] { contract.AccountIdClaim, contract.RoleClaim,
            contract.ScopeTypeClaim, contract.CompanyIdClaim, contract.TenantIdClaim, contract.PermissionClaim }
            .Any(string.IsNullOrWhiteSpace)))
            throw new InvalidOperationException("Verified actor contract requires explicit IAM claim mappings and enabled JWT.");
        services.AddSingleton(contract);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentActor, HttpCurrentActor>();
        services.AddSingleton<MessagingActorMapper>();
        services.AddSingleton<BizConnect.B2BNetworking.Application.Messaging.IRealtimeActorMapper>(s => s.GetRequiredService<MessagingActorMapper>());
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.RequireHttpsMetadata = true;
            if (!string.IsNullOrWhiteSpace(authority)) options.Authority = authority;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key is null ? null : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                ValidateLifetime = true,
                RequireExpirationTime = true,
                RequireSignedTokens = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    if (!enabled) context.Fail("IAM_JWT_CONTRACT_DEPENDENCY");
                    else if (context.HttpContext.Request.Path.StartsWithSegments("/hubs/b2b-messages") &&
                        context.Request.Query.TryGetValue("access_token", out var tokens) && tokens.Count == 1)
                        context.Token = tokens[0];
                    return Task.CompletedTask;
                }
            };
        });
        services.AddAuthorization();
        return services;
    }
}

public sealed class HttpCurrentActor(IHttpContextAccessor accessor, ActorContractOptions contract)
    : PrincipalCurrentActor(accessor.HttpContext?.User, contract);

public sealed class MessagingActorMapper(ActorContractOptions contract) : BizConnect.B2BNetworking.Application.Messaging.IRealtimeActorMapper
{
    public ICurrentActor Map(ClaimsPrincipal? principal) => new PrincipalCurrentActor(principal, contract);
}

public class PrincipalCurrentActor(ClaimsPrincipal? user, ActorContractOptions contract) : ICurrentActor
{
    private string? Read(string name)
    {
        if (!contract.Verified || user?.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(name))
            return null;
        var values = user.FindAll(name).Select(x => x.Value).ToArray();
        return values.Length == 1 ? values[0] : null;
    }
    private Guid? Id(string name) => Guid.TryParse(Read(name), out var id) && id != Guid.Empty ? id : null;
    public Guid? AccountId => Id(contract.AccountIdClaim);
    public string? Role => Read(contract.RoleClaim);
    public string? ScopeType => Read(contract.ScopeTypeClaim);
    public Guid? TenantId => Id(contract.TenantIdClaim);
    public Guid? CompanyId => Id(contract.CompanyIdClaim);
    public IReadOnlySet<string> Permissions => !contract.Verified || user?.Identity?.IsAuthenticated != true
        ? new HashSet<string>() : user.FindAll(contract.PermissionClaim).Select(x => x.Value).ToHashSet(StringComparer.Ordinal);
}
