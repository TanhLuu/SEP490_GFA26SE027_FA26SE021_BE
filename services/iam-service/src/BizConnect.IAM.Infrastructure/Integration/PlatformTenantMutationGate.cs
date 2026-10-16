using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
namespace BizConnect.IAM.Infrastructure.Integration;
public sealed class PlatformTenantMutationGate(HttpClient http, IConfiguration config, TimeProvider clock) : ITenantMutationGate
{
    public async Task<string?> DenialAsync(Guid tenantId, CancellationToken ct)
    {
        try { return await StatusAsync(tenantId, ct) == "ACTIVE" ? null : "TENANT_NOT_ACTIVE"; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { return "TENANT_STATUS_UNAVAILABLE"; }
    }
    private async Task<string> StatusAsync(Guid id, CancellationToken ct)
    {
        try
        {
            if (id == Guid.Empty || !Uri.TryCreate(config["TenantActivity:BaseUrl"], UriKind.Absolute, out var uri)
                || uri.Scheme != "https" || !string.Equals(uri.Authority, config["TenantActivity:AllowedAuthority"], StringComparison.OrdinalIgnoreCase)
                || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0) throw new InvalidOperationException();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(config["TenantActivityAuthentication:PrivateKeyPem"] ?? "");
            var kid = config["TenantActivityAuthentication:KeyId"];
            var issuer = config["TenantActivityAuthentication:Issuer"];
            if (rsa.KeySize < 2048 || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(issuer)) throw new InvalidOperationException();
            var epoch = clock.GetUtcNow().ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer, Audience = "platform-tenant-service", TokenType = "JWT",
                Claims = new Dictionary<string, object> { ["sub"] = "iam-service", ["service"] = "iam-service",
                    ["scope"] = "tenant.activity.read", ["resource_id"] = id.ToString("D"), ["jti"] = Guid.NewGuid().ToString("D"),
                    ["iat"] = epoch, ["nbf"] = epoch, ["exp"] = epoch + 120 },
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
            });
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(uri, $"api/internal/payments/tenants/{id:D}/activity"));
            request.Headers.Authorization = new("Bearer", token);
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = document.RootElement;
            if (root.GetProperty("resourceId").GetGuid() != id || !root.GetProperty("version").TryGetInt64(out var version) || version < 0)
                throw new InvalidOperationException();
            var status = root.GetProperty("status").GetString();
            if (status is not ("ACTIVE" or "SUSPENDED" or "DEACTIVATED" or "PENDING_VERIFICATION" or "PENDING" or "PROVISIONING" or "CLOSING" or "CLOSED")) throw new InvalidOperationException();
            return status;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new InvalidOperationException(); }
    }
}
