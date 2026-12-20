using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.Tenancy;

public sealed class PlatformStorageAuthenticationOptions : AuthenticationSchemeOptions
{
    /// <summary>This service's audience in platform machine tokens, e.g. <c>community-event-service</c>.</summary>
    public string Audience { get; set; } = "";
    /// <summary>The only accepted scope, e.g. <c>community.tenant-storage.manage</c>.</summary>
    public string Scope { get; set; } = "";
    /// <summary>When false, a token without <c>tenant_id</c> is accepted for a call about the platform itself; a present
    /// <c>tenant_id</c> must still be valid and becomes the <c>platform.tenant</c> claim. Default: required.</summary>
    public bool RequireTenant { get; set; } = true;
    /// <summary>Fixed claims added to every authenticated caller of this scheme, e.g. a producer name.</summary>
    public IList<KeyValuePair<string, string>> Claims { get; } = [];
}

/// <summary>Platform machine trust: each scheme accepts exactly one scope (association storage provisioning by default,
/// see <see cref="TenantSchemaHttp.AddPlatformServiceAuthentication"/> for others). Never accepts end-user or
/// header-declared authority. Trust settings: <c>PlatformServiceAuthentication:Issuer|KeyId|PublicKeyPem</c>.</summary>
public sealed class PlatformStorageAuthentication(IOptionsMonitor<PlatformStorageAuthenticationOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration config) : AuthenticationHandler<PlatformStorageAuthenticationOptions>(options, logger, encoder)
{
    public const string SchemeName = "PlatformService";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var shared = new BizConnect.Auth.ServiceTokenAuthenticationOptions
        {
            Section = "PlatformServiceAuthentication",
            Audience = Options.Audience,
            Subject = "platform-tenant-service",
            Scope = Options.Scope,
            ScopeIsSpaceSeparatedList = true,
            EmitScopeClaim = true,
            RequireTenant = Options.RequireTenant,
            TrustNotConfiguredMessage = "Platform service trust is not configured.",
            InvalidHeaderMessage = "Invalid service authentication.",
            InvalidTrustMessage = "Invalid service trust.",
            InvalidTokenMessage = "Invalid service authentication."
        };
        shared.Bindings.Add(new BizConnect.Auth.ServiceTokenBinding
        {
            SourceClaim = "tenant_id",
            OutputClaim = "platform.tenant",
            Kind = BizConnect.Auth.ServiceTokenBindingKind.OptionalTenant,
            FailureMessage = "A signed tenant scope is required."
        });
        foreach (var claim in Options.Claims)
            shared.Claims.Add(claim);
        return BizConnect.Auth.ServiceTokenAuthenticationCore.AuthenticateAsync(Context, config, shared, Scheme.Name, Logger);
    }
}

public static class TenantSchemaHttp
{
    public static AuthenticationBuilder AddPlatformStorageAuthentication(this IServiceCollection services, string audience, string scope) =>
        services.AddPlatformServiceAuthentication(PlatformStorageAuthentication.SchemeName, audience, scope);

    /// <summary>Another Platform machine scheme with its own single scope, for an endpoint that must not accept the
    /// storage scope (or vice versa): one scope per purpose, so a token for one purpose opens nothing else.</summary>
    public static AuthenticationBuilder AddPlatformServiceAuthentication(this IServiceCollection services, string schemeName, string audience,
        string scope, Action<PlatformStorageAuthenticationOptions>? configure = null) =>
        services.AddAuthentication().AddScheme<PlatformStorageAuthenticationOptions, PlatformStorageAuthentication>(
            schemeName, options => { options.Audience = audience; options.Scope = scope; configure?.Invoke(options); });

    /// <summary><c>POST api/internal/tenant-storage/{tenantId}</c>: makes the association's storage ready. Idempotent:
    /// creates or upgrades the association's schema and answers READY only when complete.
    /// <c>GET</c> on the same path only reads its state (for the Super Admin view); it never creates anything.
    /// Private and machine-only; the Gateway blocks /api/internal.</summary>
    public static IEndpointConventionBuilder MapTenantStorage(this IEndpointRouteBuilder app)
    {
        var storageRoutes = app.MapGroup("api/internal/tenant-storage")
            .RequireAuthorization(policy => policy.AddAuthenticationSchemes(PlatformStorageAuthentication.SchemeName).RequireAuthenticatedUser());
        storageRoutes.MapPost("{tenantId:guid}", (Guid tenantId, HttpContext context,
                TenantSchemaProvisioner provisioner, CancellationToken ct) =>
                EnsureStorageAsync(tenantId, context.User, provisioner, ct));
        storageRoutes.MapGet("{tenantId:guid}", (Guid tenantId, HttpContext context,
                TenantSchemaRegistry registry, CancellationToken ct) =>
                StorageStatusAsync(tenantId, context.User, registry, ct));
        return storageRoutes;
    }

    /// <summary>The association's storage state: MISSING (no schema yet), PROVISIONING, READY or FAILED.</summary>
    public static async Task<IResult> StorageStatusAsync(Guid tenantId, ClaimsPrincipal caller,
        TenantSchemaRegistry registry, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || caller.FindFirst("platform.tenant")?.Value != tenantId.ToString("D"))
            return Results.Forbid(authenticationSchemes: [PlatformStorageAuthentication.SchemeName]);
        var state = await registry.FindAsync(tenantId, ct);
        return Results.Ok(new { tenantId, status = state?.Status ?? "MISSING", failureCode = state?.FailureCode });
    }

    public static async Task<IResult> EnsureStorageAsync(Guid tenantId, ClaimsPrincipal caller,
        TenantSchemaProvisioner provisioner, CancellationToken ct)
    {
        // The signed tenant of the platform token must be the association being provisioned.
        if (tenantId == Guid.Empty || caller.FindFirst("platform.tenant")?.Value != tenantId.ToString("D"))
            return Results.Forbid(authenticationSchemes: [PlatformStorageAuthentication.SchemeName]);
        var state = await provisioner.EnsureAsync(tenantId, ct);
        return Results.Ok(new { tenantId, status = state.Status });
    }

    /// <summary>Operator commands: <c>dotnet run -- tenant-schemas status|upgrade</c>.
    /// Prints association ids, states and row counts only; never connection strings or credentials.</summary>
    public static async Task<int> RunCommandAsync(IServiceProvider services, string[] args, TextWriter output, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var registry = provider.GetRequiredService<TenantSchemaRegistry>();
        var provisioner = provider.GetRequiredService<TenantSchemaProvisioner>();
        switch (args)
        {
            case ["status"]:
            {
                var known = provisioner.KnownMigrations();
                await output.WriteLineAsync($"Số migration của schema hiệp hội: {known}.");
                foreach (var state in await registry.ListAsync(ct))
                    await output.WriteLineAsync($"{state.TenantId:D} {state.Status} {state.AppliedMigrations}/{known} {state.FailureCode}");
                return 0;
            }
            case ["upgrade"]:
                foreach (var tenant in await registry.ReadyTenantsAsync(ct))
                {
                    var state = await provisioner.EnsureAsync(tenant, ct);
                    await output.WriteLineAsync($"{tenant:D} {state.Status} {state.AppliedMigrations}");
                }
                return 0;
            default:
                await output.WriteLineAsync("Cách dùng: tenant-schemas status | upgrade");
                return 2;
        }
    }
}
