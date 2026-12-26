using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using BizConnect.Auth;
using BizConnect.Http;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Infrastructure.External;
public sealed class PlatformMembershipQuotaClient(HttpClient http, IConfiguration config, IHostEnvironment environment, TimeProvider clock, string? correlationId = null) : IPlatformMembershipQuota, IAssociationNameLookup, IDisposable
{
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => ReadAsync(tenant, "quotas", "ACTIVE_MEMBERS", root =>
    {
        if (!root.GetProperty("operational").GetBoolean())
            throw new BusinessException(403, "PLATFORM_OPERATIONAL_ACCESS_DENIED");
        var limit = root.GetProperty("limitValue");
        if (limit.ValueKind == JsonValueKind.Null)
            return (decimal?)null;
        if (!limit.TryGetDecimal(out var value) || value < 0 || value != decimal.Truncate(value))
            throw Unavailable();
        return value;
    }, ct);
    public Task<bool> AiAssistantEnabledAsync(Guid tenant, CancellationToken ct) => ReadAsync(tenant, "package-capabilities", "AI_ACCESS", root => root.GetProperty("isEnabled").GetBoolean(), ct);
    public async Task<string?> FindNameAsync(Guid tenantId, CancellationToken ct)
    {
        try
        {
            using var body = await GetAsync(tenantId, $"api/internal/associations/{tenantId:D}/name", ct);
            var root = body.RootElement;
            return root.GetProperty("tenantId").GetGuid() == tenantId && root.GetProperty("displayName").GetString() is { } name && !string.IsNullOrWhiteSpace(name) ? name.Trim() : null;
        }
        catch (Exception error)when (error is BusinessException or HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or CryptographicException or ArgumentException)
        {
            return null;
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task<T> ReadAsync<T>(Guid tenant, string resource, string code, Func<JsonElement, T> read, CancellationToken ct)
    {
        try
        {
            using var body = await GetAsync(tenant, $"api/internal/{resource}/tenants/{tenant:D}/{code}", ct);
            var root = body.RootElement;
            if (root.GetProperty("tenantId").GetGuid() != tenant || root.GetProperty("code").GetString() != code || !root.GetProperty("evaluatedAt").TryGetDateTimeOffset(out var at) || !root.GetProperty("validUntil").TryGetDateTimeOffset(out var until) || at > clock.GetUtcNow().AddSeconds(1) || until <= clock.GetUtcNow() || until <= at || until - at > TimeSpan.FromSeconds(10))
                throw Unavailable();
            return read(root);
        }
        catch (Exception error)when (error is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or CryptographicException or ArgumentException)
        {
            throw Unavailable();
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw Unavailable();
        }
    }

    private async Task<JsonDocument> GetAsync(Guid tenant, string path, CancellationToken ct)
    {
        if (tenant == Guid.Empty || !TrustedEndpoint.TryResolve(config["PlatformQuotas:BaseUrl"], null, new TrustedEndpointOptions
            {
                RequireAllowedAuthority = false,
                RequireRootPath = false,
                AllowLocalHttp = true,
                IsDevelopment = environment.IsDevelopment()
            }, out var endpoint))
            throw Unavailable();
        var issuer = config["IamCompanyServiceAuthentication:Issuer"];
        var kid = config["IamCompanyServiceAuthentication:KeyId"];
        var pem = config["IamCompanyServiceAuthentication:PrivateKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem) || !pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) && !pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal))
            throw Unavailable();
        var signing = SigningKeys.FromPem(pem, kid);
        var now = clock.GetUtcNow();
        var epoch = now.ToUnixTimeSeconds();
        var token = new JsonWebTokenHandler
        {
            SetDefaultTimesOnTokenCreation = false
        }.CreateToken(new SecurityTokenDescriptor { Issuer = issuer, Audience = "platform-tenant-service", TokenType = "JWT", Claims = new Dictionary<string, object> { ["sub"] = "company-membership-service", ["service"] = "company-membership-service", ["scope"] = "platform.quota.read", ["tenant_id"] = tenant.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = epoch, ["nbf"] = epoch, ["exp"] = epoch + 120 }, SigningCredentials = SigningKeys.Credentials(signing) });
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("X-Correlation-ID", string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("D") : correlationId);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw Unavailable();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    private static BusinessException Unavailable() => new(503, "PLATFORM_QUOTA_UNAVAILABLE");
    public void Dispose() => http.Dispose();
}
