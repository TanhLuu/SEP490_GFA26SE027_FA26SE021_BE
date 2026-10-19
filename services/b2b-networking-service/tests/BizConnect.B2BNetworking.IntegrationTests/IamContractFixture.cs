using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
namespace BizConnect.B2BNetworking.IntegrationTests;
// Test-only remote authority. Tokens deliberately contain no roles, company, tenant or permissions.
public sealed class IamContractFixture : HttpMessageHandler
{
    public bool Unavailable { get; set; }
    public bool MfaVerified { get; set; } = true;
    private sealed record Context(Guid Account, Guid Company, string Role, Guid? Tenant, bool StaffPermission);
    private static readonly string privateKey = RSA.Create(2048).ExportPkcs8PrivateKeyPem();
    public static readonly string PublicKey = Public();
    private static readonly ConcurrentDictionary<string, Context> contexts = new();
    private static string Public() { using var rsa = RSA.Create(); rsa.ImportFromPem(privateKey); return rsa.ExportSubjectPublicKeyInfoPem(); }
    public static string Token(Guid company, Guid account, string role, Guid? tenant, bool staffPermission,
        string issuer, string audience, bool wrongKey, bool expired, bool includeAccount)
    {
        using var rsa = RSA.Create(2048); if (!wrongKey) rsa.ImportFromPem(privateKey);
        var jti = Guid.NewGuid().ToString("D"); contexts[jti] = new(account, company, role, tenant, staffPermission);
        var now = DateTimeOffset.UtcNow.AddMinutes(expired ? -120 : -1).ToUnixTimeSeconds();
        var claims = new Dictionary<string, object> { ["sid"] = Guid.NewGuid().ToString("D"), ["sst"] = Guid.NewGuid().ToString("D"),
            ["jti"] = jti, ["iat"] = now, ["nbf"] = now, ["exp"] = now + 3600 };
        if (includeAccount) claims["sub"] = account.ToString("D");
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        { Issuer = issuer, Audience = audience, TokenType = "JWT", Claims = claims,
            SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = "test-iam-key", CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256) });
    }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // This fixture implements REST. Explicit gRPC Unimplemented exercises the
        // supported fallback rather than returning JSON with an invalid gRPC body.
        if (request.RequestUri!.AbsolutePath.StartsWith("/bizconnect.", StringComparison.Ordinal))
            return Task.FromResult(Reconciliation.Wire.Rpc(code: Grpc.Core.StatusCode.Unimplemented));
        if (Unavailable) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var token = new JsonWebToken(request.Headers.Authorization!.Parameter!);
        if (!contexts.TryGetValue(token.Id, out var context)) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        object? payload;
        if (request.RequestUri!.AbsolutePath == "/api/accounts/me") payload = new { accountId = context.Account, status = "ACTIVE", emailVerifiedAt = DateTimeOffset.UtcNow.AddDays(-1) };
        else if (request.RequestUri.Query.Contains("scopeType=PLATFORM", StringComparison.Ordinal))
            payload = new { scopeType = "PLATFORM", scopeId = (string?)null, roles = context.Role == "SUPER_ADMIN" ? new[] { new { code = "SUPER_ADMIN", type = "SYSTEM" } } : Array.Empty<object>(), permissions = Array.Empty<string>(), mfaVerified = MfaVerified };
        else if (request.RequestUri.AbsolutePath.EndsWith("company-access", StringComparison.Ordinal))
        {
            if (context.Role != "BUSINESS_OWNER") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
            payload = Scope("COMPANY", context.Company, "BUSINESS_OWNER", false);
        }
        else
        {
            var selected = request.RequestUri.Query.Split("scopeId=").Last();
            payload = Guid.TryParse(selected, out var tenant) && tenant == context.Tenant && context.Role != "BUSINESS_OWNER"
                ? Scope("TENANT", tenant, context.Role, context.StaffPermission)
                : new { scopeType = "TENANT", scopeId = Guid.TryParse(selected, out var parsed) ? parsed : Guid.Empty, roles = Array.Empty<object>(), permissions = Array.Empty<string>(), mfaVerified = MfaVerified };
        }
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json") });
    }
    private static object Scope(string type, Guid id, string role, bool permitted) => new
    {
        scopeType = type, scopeId = id,
        roles = new[] { new { code = role, type = role == "TEST_ASSOCIATION_STAFF" ? "CUSTOM" : "SYSTEM" } },
        permissions = role == "ASSOCIATION_ADMIN" || permitted ? new[] { "B2B_OPPORTUNITY_MANAGE", "B2B_INTRODUCTION_MANAGE" } : Array.Empty<string>(), mfaVerified = true
    };
}
public sealed class CompanyAuthorityTestState
{
    public List<Guid> RefreshedCompanies { get; } = [];
}
public sealed class TestCompanyAuthority(B2BNetworkingDbContext db, CompanyAuthorityTestState state) : ICompanyAuthority
{
    public async Task<bool> RefreshAsync(Guid company, CancellationToken ct)
    {
        state.RefreshedCompanies.Add(company);
        return (await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.CompanyId == company, ct))?.Status is null or "ACTIVE";
    }
    public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
}
