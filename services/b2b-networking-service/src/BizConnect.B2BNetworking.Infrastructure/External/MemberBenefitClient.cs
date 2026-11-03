using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.B2BNetworking.Infrastructure.External;

public sealed class MemberBenefitClient(HttpClient http, IConfiguration config, IHostEnvironment environment) : IMemberBenefitBoundary
{
    public async Task<MemberBenefitResult> ConsumeAsync(MemberBenefitRequest request, CancellationToken ct)
    {
        var result = await PostAsync<MemberBenefitResult>("consume", request.TenantId, request.CompanyId, request, ct);
        if (result.Used < 0 || result.Limit < 0 || result.Remaining < 0) throw Unavailable();
        return result;
    }
    public async Task ReleaseAsync(MemberBenefitRequest request, CancellationToken ct) =>
        _ = await PostAsync<MemberBenefitResult>("release", request.TenantId, request.CompanyId, request, ct);
    public async Task RegisterExistingAsync(Guid tenant, Guid company, string code, IReadOnlyList<string> references, CancellationToken ct)
    {
        var size = config.GetValue<int>("MembershipBenefits:BaselineReferenceBatchSize");
        if (size <= 0) throw Unavailable();
        foreach (var batch in references.Chunk(size))
            _ = await PostAsync<int>("existing-concurrent", tenant, company,
                new { tenantId = tenant, companyId = company, benefitCode = code, sourceService = "b2b-networking-service", sourceReferences = batch }, ct);
    }
    private async Task<T> PostAsync<T>(string action, Guid tenant, Guid company, object body, CancellationToken ct)
    {
        if (!Uri.TryCreate(config["MembershipBenefits:BaseUrl"], UriKind.Absolute, out var root)
            || root.AbsolutePath != "/" || root.Query.Length != 0 || root.Fragment.Length != 0 || root.UserInfo.Length != 0
            || !string.Equals(root.Authority, config["MembershipBenefits:AllowedAuthority"], StringComparison.OrdinalIgnoreCase)
            || root.Scheme != "https" && !(environment.IsDevelopment() && config.GetValue<bool>("MembershipBenefits:AllowLocalHttp")
                && root.Scheme == "http" && (root.IsLoopback || root.Host == "company-membership-service"))) throw Unavailable();
        try
        {
            using var rsa = RSA.Create();
            var pem = config["B2BServiceAuthentication:PrivateKeyPem"]; var kid = config["B2BServiceAuthentication:KeyId"];
            var issuer = config["B2BServiceAuthentication:Issuer"];
            if (new[] { pem, kid, issuer }.Any(string.IsNullOrWhiteSpace)) throw Unavailable();
            rsa.ImportFromPem(pem); if (rsa.KeySize < 2048) throw Unavailable();
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor {
                Issuer = issuer, Audience = "company-membership-service", TokenType = "JWT",
                Claims = new Dictionary<string, object> { ["sub"] = "b2b-networking-service", ["service"] = "b2b-networking-service",
                    ["scope"] = "membership.benefits.write", ["tenant_id"] = tenant.ToString("D"), ["company_id"] = company.ToString("D"),
                    ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120, ["jti"] = Guid.NewGuid().ToString("D") },
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid,
                    CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256) });
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(root, "api/internal/membership-allowances/" + action));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); request.Content = JsonContent.Create(body);
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var code = "MEMBERSHIP_BENEFIT_UNAVAILABLE";
                if (response.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Conflict)
                {
                    using var error = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
                    if (error.RootElement.TryGetProperty("code", out var value) && value.GetString() is
                        "MEMBERSHIP_BENEFIT_LIMIT_REACHED" or "MEMBERSHIP_BENEFIT_NOT_INCLUDED" or "MEMBERSHIP_NOT_ACTIVE" or "TENANT_NOT_ACTIVE" or "ACTIVE_COMPANY_REQUIRED" or "BENEFIT_IDEMPOTENCY_CONFLICT")
                        code = value.GetString()!;
                }
                throw new RequestFailure(code == "MEMBERSHIP_BENEFIT_UNAVAILABLE" ? 503 : (int)response.StatusCode, code);
            }
            return (await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct)) ?? throw Unavailable();
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or CryptographicException or ArgumentException)
        { throw Unavailable(); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
    }
    private static RequestFailure Unavailable() => new(503, "MEMBERSHIP_BENEFIT_UNAVAILABLE");
}
