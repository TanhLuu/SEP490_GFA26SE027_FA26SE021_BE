using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

// Narrow owner-to-projection HTTP contract using the existing outbound RS256 service-identity pattern.
public sealed class AiMembershipProjectionClient(HttpClient client, IConfiguration config, TimeProvider clock) : IAiMembershipProjectionClient, IDisposable
{
    private static BusinessException Missing() => new(503, "AI_SYNC_NOT_CONFIGURED");
    public async Task SendAsync(AiMembershipSnapshot snapshot, CancellationToken ct)
    {
        var authority = config["AiContext:AllowedAuthority"];
        var localHttp = config["AiContext:AllowLocalHttp"] == "true" && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        if (string.IsNullOrWhiteSpace(authority) || !Uri.TryCreate(config["AiContext:BaseUrl"], UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/" ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(uri.Scheme == "http" && localHttp && (uri.IsLoopback || uri.Host == "ai-service")))) throw Missing();
        var issuer = config["AiServiceAuthentication:Issuer"];
        var audience = config["AiServiceAuthentication:Audience"];
        var kid = config["AiServiceAuthentication:KeyId"];
        var pem = config["AiServiceAuthentication:PrivateKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || issuer.Length > 500 || issuer.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(audience) || audience.Length > 500 || audience.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(kid) || kid.Length > 128 || kid.Any(char.IsControl) || string.IsNullOrWhiteSpace(pem)) throw Missing();
        try
        {
            using var rsa = RSA.Create();
            if (!pem.StartsWith("-----BEGIN PRIVATE KEY-----", StringComparison.Ordinal) &&
                !pem.StartsWith("-----BEGIN RSA PRIVATE KEY-----", StringComparison.Ordinal)) throw Missing();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw Missing();
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer, Audience = audience, TokenType = "JWT",
                Claims = new Dictionary<string, object> { ["sub"] = "company-membership-service", ["service"] = "company-membership-service",
                    ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120, ["jti"] = Guid.NewGuid().ToString("D") },
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid,
                    CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
            });
            using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(uri, "/internal/ai/company-memberships"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
            request.Content = JsonContent.Create(snapshot, options: new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower });
            using var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw new BusinessException(503, "AI_SYNC_REJECTED");
            // Never log tokens, profile bodies or downstream exception text. No retry: operator can repeat the bounded sync.
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException or SecurityTokenException) { throw Missing(); }
        catch (HttpRequestException) { throw new BusinessException(503, "AI_SYNC_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new BusinessException(503, "AI_SYNC_TIMEOUT"); }
    }
    public void Dispose() => client.Dispose();
}
