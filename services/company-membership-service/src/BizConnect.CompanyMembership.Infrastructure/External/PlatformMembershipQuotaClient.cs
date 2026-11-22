using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
namespace BizConnect.CompanyMembership.Infrastructure.External;
public sealed class PlatformMembershipQuotaClient(HttpClient http, IConfiguration config, IHostEnvironment environment, TimeProvider clock, string? correlationId = null) : IPlatformMembershipQuota, IDisposable
{
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => ReadAsync(tenant, "ACTIVE_MEMBERS", ct);
    public async Task<long> AiQuestionsAsync(Guid tenant, CancellationToken ct) => // Older plans may have no question allowance after the token-quota cutover.
 // As in Platform's AI entitlement resolver, absence grants no AI usage.
    checked((long)(await ReadAsync(tenant, "AI_QUESTIONS_PER_MEMBER_MONTH", ct) ?? 0));
    private async Task<decimal?> ReadAsync(Guid tenant, string code, CancellationToken ct)
    {
        try
        {
            if (tenant == Guid.Empty || !Uri.TryCreate(config["PlatformQuotas:BaseUrl"], UriKind.Absolute, out var endpoint) || endpoint.UserInfo.Length != 0 || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0 || !(endpoint.Scheme == "https" || environment.IsDevelopment() && endpoint.Scheme == "http" && endpoint.IsLoopback))
                throw Unavailable();
            var issuer = config["IamCompanyServiceAuthentication:Issuer"];
            var kid = config["IamCompanyServiceAuthentication:KeyId"];
            var pem = config["IamCompanyServiceAuthentication:PrivateKeyPem"];
            if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem) || !pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) && !pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal))
                throw Unavailable();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048 || rsa.ExportParameters(true).D is null)
                throw Unavailable();
            var now = clock.GetUtcNow();
            var epoch = now.ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler
            {
                SetDefaultTimesOnTokenCreation = false
            }.CreateToken(new SecurityTokenDescriptor { Issuer = issuer, Audience = "platform-tenant-service", TokenType = "JWT", Claims = new Dictionary<string, object> { ["sub"] = "company-membership-service", ["service"] = "company-membership-service", ["scope"] = "platform.quota.read", ["tenant_id"] = tenant.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = epoch, ["nbf"] = epoch, ["exp"] = epoch + 120 }, SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256) });
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, $"api/internal/quotas/tenants/{tenant:D}/{code}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Correlation-ID", string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString("D") : correlationId);
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw Unavailable();
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = body.RootElement;
            if (root.GetProperty("tenantId").GetGuid() != tenant || root.GetProperty("code").GetString() != code || !root.GetProperty("evaluatedAt").TryGetDateTimeOffset(out var at) || !root.GetProperty("validUntil").TryGetDateTimeOffset(out var until) || at > clock.GetUtcNow().AddSeconds(1) || until <= clock.GetUtcNow() || until <= at || until - at > TimeSpan.FromSeconds(10))
                throw Unavailable();
            if (!root.GetProperty("operational").GetBoolean())
            {
                if (code == "AI_QUESTIONS_PER_MEMBER_MONTH")
                    return 0;
                throw new BusinessException(403, "PLATFORM_OPERATIONAL_ACCESS_DENIED");
            }

            var limit = root.GetProperty("limitValue");
            if (limit.ValueKind == JsonValueKind.Null)
                return null;
            if (!limit.TryGetDecimal(out var value) || value < 0 || value != decimal.Truncate(value))
                throw Unavailable();
            return value;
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

    private static BusinessException Unavailable() => new(503, "PLATFORM_QUOTA_UNAVAILABLE");
    public void Dispose() => http.Dispose();
}
