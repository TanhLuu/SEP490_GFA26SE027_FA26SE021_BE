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
}

/// <summary>Platform machine trust for association storage provisioning only. Never accepts end-user or
/// header-declared authority. Trust settings: <c>PlatformServiceAuthentication:Issuer|KeyId|PublicKeyPem</c>.</summary>
public sealed class PlatformStorageAuthentication(IOptionsMonitor<PlatformStorageAuthenticationOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration config) : AuthenticationHandler<PlatformStorageAuthenticationOptions>(options, logger, encoder)
{
    public const string SchemeName = "PlatformService";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var headers = Request.Headers.Authorization;
        if (headers.Count == 0) return AuthenticateResult.NoResult();
        if (headers.Count != 1 || !headers[0]!.StartsWith("Bearer ", StringComparison.Ordinal) || headers[0]!.Length > 8199)
            return AuthenticateResult.Fail("Invalid service authentication.");
        var issuer = config["PlatformServiceAuthentication:Issuer"];
        var kid = config["PlatformServiceAuthentication:KeyId"];
        var pem = config["PlatformServiceAuthentication:PublicKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem) || string.IsNullOrWhiteSpace(Options.Audience) || string.IsNullOrWhiteSpace(Options.Scope))
            return AuthenticateResult.Fail("Platform service trust is not configured.");
        using var rsa = RSA.Create();
        try
        {
            if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal)) throw new CryptographicException();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw new CryptographicException();
        }
        catch (Exception e) when (e is ArgumentException or CryptographicException)
        { return AuthenticateResult.Fail("Invalid service trust."); }
        var result = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = 8192 }.ValidateTokenAsync(headers[0]![7..], new()
        {
            RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } },
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidTypes = ["JWT"], TryAllIssuerSigningKeys = false,
            ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = Options.Audience,
            ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(15), IncludeTokenOnFailedValidation = false
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token || token.Kid != kid
            || token.Subject != "platform-tenant-service" || !token.TryGetPayloadValue<string>("service", out var service) || service != token.Subject
            || token.TryGetPayloadValue<string>("sid", out _) || token.TryGetPayloadValue<string>("sst", out _)
            || !token.TryGetPayloadValue<string>("scope", out var scopes) || !scopes.Split(' ').Contains(Options.Scope)
            || !token.TryGetPayloadValue<string>("jti", out var tokenId) || !Guid.TryParse(tokenId, out var id) || id == Guid.Empty
            || !token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("nbf", out var begins)
            || !token.TryGetPayloadValue<long>("exp", out var expires) || issued != begins || expires <= issued || expires - issued > 300
            || issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 15)
            return AuthenticateResult.Fail("Invalid service authentication.");
        if (!token.TryGetPayloadValue<string>("tenant_id", out var tenant) || !Guid.TryParse(tenant, out var tenantId) || tenantId == Guid.Empty)
            return AuthenticateResult.Fail("A signed tenant scope is required.");
        return AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(
            [new("sub", service), new("scope", Options.Scope), new("platform.tenant", tenantId.ToString("D"))], SchemeName)), SchemeName));
    }
}

public static class TenantSchemaHttp
{
    public static AuthenticationBuilder AddPlatformStorageAuthentication(this IServiceCollection services, string audience, string scope) =>
        services.AddAuthentication().AddScheme<PlatformStorageAuthenticationOptions, PlatformStorageAuthentication>(
            PlatformStorageAuthentication.SchemeName, options => { options.Audience = audience; options.Scope = scope; });

    /// <summary><c>POST api/internal/tenant-storage/{tenantId}</c>: makes the association's storage ready. Idempotent:
    /// Shared storage is always ready; Isolated creates or upgrades the schema and answers READY only when complete.
    /// <c>GET</c> on the same path only reads its state (for the Super Admin view); it never creates anything.
    /// Private and machine-only; the Gateway blocks /api/internal.</summary>
    public static IEndpointConventionBuilder MapTenantStorage(this IEndpointRouteBuilder app)
    {
        var storageRoutes = app.MapGroup("api/internal/tenant-storage")
            .RequireAuthorization(policy => policy.AddAuthenticationSchemes(PlatformStorageAuthentication.SchemeName).RequireAuthenticatedUser());
        storageRoutes.MapPost("{tenantId:guid}", (Guid tenantId, HttpContext context,
                TenantSchemaSettings storage, TenantSchemaProvisioner provisioner, CancellationToken ct) =>
                EnsureStorageAsync(tenantId, context.User, storage, provisioner, ct));
        storageRoutes.MapGet("{tenantId:guid}", (Guid tenantId, HttpContext context, TenantSchemaSettings storage,
                TenantSchemaRegistry registry, TenantSchemaProvisioner provisioner, CancellationToken ct) =>
                StorageStatusAsync(tenantId, context.User, storage, registry, provisioner, ct));
        return storageRoutes;
    }

    /// <summary>The association's storage state: SHARED, MISSING (no schema yet), PROVISIONING, READY or FAILED, with the
    /// applied and known association migrations (a READY schema behind them needs <c>tenant-schemas upgrade</c>).</summary>
    public static async Task<IResult> StorageStatusAsync(Guid tenantId, ClaimsPrincipal caller, TenantSchemaSettings storage,
        TenantSchemaRegistry registry, TenantSchemaProvisioner provisioner, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || caller.FindFirst("platform.tenant")?.Value != tenantId.ToString("D"))
            return Results.Forbid(authenticationSchemes: [PlatformStorageAuthentication.SchemeName]);
        if (storage.Mode == TenantStorageMode.Shared) return Results.Ok(new { tenantId, status = "SHARED" });
        var state = await registry.FindAsync(tenantId, ct);
        var known = provisioner.KnownMigrations();
        return Results.Ok(state is null
            ? new { tenantId, status = "MISSING", schemaVersion = (int?)null, latestVersion = known, failureCode = (string?)null, updatedAt = (DateTimeOffset?)null }
            : new { tenantId, status = state.Status, schemaVersion = (int?)state.AppliedMigrations, latestVersion = known, failureCode = state.FailureCode,
                updatedAt = (DateTimeOffset?)state.UpdatedAt });
    }

    public static async Task<IResult> EnsureStorageAsync(Guid tenantId, ClaimsPrincipal caller, TenantSchemaSettings storage,
        TenantSchemaProvisioner provisioner, CancellationToken ct)
    {
        // The signed tenant of the platform token must be the association being provisioned.
        if (tenantId == Guid.Empty || caller.FindFirst("platform.tenant")?.Value != tenantId.ToString("D"))
            return Results.Forbid(authenticationSchemes: [PlatformStorageAuthentication.SchemeName]);
        if (storage.Mode == TenantStorageMode.Shared) return Results.Ok(new { tenantId, status = "SHARED" });
        var state = await provisioner.EnsureAsync(tenantId, ct);
        return Results.Ok(new { tenantId, status = state.Status, schemaVersion = state.AppliedMigrations });
    }

    /// <summary>Operator commands: <c>dotnet run -- tenant-schemas status|cutover [--dry-run]|upgrade</c>.
    /// Prints association ids, states and row counts only; never connection strings or credentials.</summary>
    public static async Task<int> RunCommandAsync(IServiceProvider services, string[] args, TextWriter output, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var storage = provider.GetRequiredService<TenantSchemaSettings>();
        var registry = provider.GetRequiredService<TenantSchemaRegistry>();
        var provisioner = provider.GetRequiredService<TenantSchemaProvisioner>();
        switch (args)
        {
            case ["status"]:
            {
                var known = provisioner.KnownMigrations();
                await output.WriteLineAsync($"Chế độ lưu trữ: {storage.Mode}. Số migration của schema hiệp hội: {known}.");
                foreach (var state in await registry.ListAsync(ct))
                    await output.WriteLineAsync($"{state.TenantId:D} {state.Status} {state.AppliedMigrations}/{known} {state.FailureCode}");
                return 0;
            }
            case ["cutover", .. var options] when options.All(o => o == "--dry-run"):
            {
                if (storage.Mode != TenantStorageMode.Shared)
                {
                    await output.WriteLineAsync("Chỉ chạy cutover khi TenantSchemas:Mode = Shared và service đã dừng.");
                    return 2;
                }
                try
                {
                    var report = await provider.GetRequiredService<TenantSchemaCutover>().RunAsync(options.Length > 0, ct);
                    await output.WriteLineAsync(report.DryRun ? "Chạy thử: không ghi dữ liệu." : "Đã chép dữ liệu sang schema của từng hiệp hội.");
                    foreach (var tenant in report.Tenants)
                    {
                        await output.WriteLineAsync($"{tenant.TenantId:D} {tenant.Outcome}");
                        foreach (var table in tenant.Tables.Where(t => t.Rows > 0))
                            await output.WriteLineAsync($"    {table.Table}: {table.Rows}");
                    }
                    await output.WriteLineAsync($"Message lịch sử không gắn hiệp hội (giữ ở public): {report.UnattributedHistoricalMessages}");
                    return 0;
                }
                catch (TenantSchemaCutoverException error)
                {
                    await output.WriteLineAsync($"Dừng cutover, chưa ghi dữ liệu của hiệp hội đang xử lý: {error.Code}");
                    return 1;
                }
            }
            case ["upgrade"]:
                foreach (var tenant in await registry.ReadyTenantsAsync(ct))
                {
                    var state = await provisioner.EnsureAsync(tenant, ct);
                    await output.WriteLineAsync($"{tenant:D} {state.Status} {state.AppliedMigrations}");
                }
                return 0;
            default:
                await output.WriteLineAsync("Cách dùng: tenant-schemas status | cutover [--dry-run] | upgrade");
                return 2;
        }
    }
}
