using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.AiAdministration;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class AiAdministrationClient(HttpClient http, IConfiguration config, TimeProvider clock) : IAiAdministrationClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    public async Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
    {
        var local = config["ASPNETCORE_ENVIRONMENT"] == "Development" && config.GetValue("AiEntitlement:AllowLocalHttp", false);
        if (!Uri.TryCreate(config["AiEntitlement:BaseUrl"], UriKind.Absolute, out var root)
            || !string.Equals(root.Authority, config["AiEntitlement:AllowedAuthority"], StringComparison.OrdinalIgnoreCase)
            || root.AbsolutePath != "/" || root.UserInfo.Length != 0 || root.Query.Length != 0 || root.Fragment.Length != 0
            || (root.Scheme != "https" && !(root.Scheme == "http" && local && (root.IsLoopback || root.Host == "ai-service"))))
            throw new AiAdministrationFailure(503, "AI_ADMIN_NOT_CONFIGURED");
        var (path, type) = operation switch
        {
            AiAdminOperation.Statistics => ("statistics", typeof(AiStatistics)),
            AiAdminOperation.CacheStatus => (tenant is null ? "cache" : $"cache?tenant_id={tenant:D}", typeof(AiCacheStatus)),
            AiAdminOperation.ResetCache => ("cache/reset", typeof(AiCacheResetResponse)),
            AiAdminOperation.UsagePolicy or AiAdminOperation.PutUsagePolicy => ("usage-policy", typeof(AiUsagePolicyResponse)),
            AiAdminOperation.TenantModelPolicy => ($"tenants/{tenant:D}/model-policy", typeof(AiTenantModelPolicy)),
            AiAdminOperation.TestProvider => ($"providers/{Uri.EscapeDataString(code!)}/test", typeof(AiConnectionResponse)),
            AiAdminOperation.TestModel => ($"models/{Uri.EscapeDataString(code!)}/test", typeof(AiConnectionResponse)),
            AiAdminOperation.Providers => ("providers", typeof(AiProviderResponse[])),
            AiAdminOperation.PutProvider => ($"providers/{Uri.EscapeDataString(code!)}", typeof(AiProviderResponse)),
            AiAdminOperation.Models => ("models", typeof(AiModelResponse[])),
            AiAdminOperation.PutModel => ($"models/{Uri.EscapeDataString(code!)}", typeof(AiModelResponse)),
            AiAdminOperation.DeleteProvider => ($"providers/{Uri.EscapeDataString(code!)}", typeof(AiDeletionResponse)),
            AiAdminOperation.DeleteModel => ($"models/{Uri.EscapeDataString(code!)}?provider_code={Uri.EscapeDataString(((AiModelConnectionRequest)body!).ProviderCode)}", typeof(AiDeletionResponse)),
            AiAdminOperation.TokenUsage => ($"tenants/{tenant:D}/token-usage", typeof(AiTokenUsage)),
            AiAdminOperation.ResetTokens => ("token-usage/reset", typeof(AiTokenResetResponse)),
            AiAdminOperation.Adapters => ("adapters", typeof(AiAdapterResponse[])),
            AiAdminOperation.AvailableModels => ($"providers/{Uri.EscapeDataString(code!)}/available-models", typeof(AiAvailableModelsResponse)),
            _ => throw new AiAdministrationFailure(400, "AI_ADMIN_INVALID_OPERATION")
        };
        try
        {
            var issuer = config["AiServiceAuthentication:Issuer"]; var audience = config["AiServiceAuthentication:Audience"];
            var kid = config["AiServiceAuthentication:KeyId"]; var keyPath = config["AiServiceAuthentication:PrivateKeyPath"];
            if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(keyPath)
                || kid is null || !Regex.IsMatch(kid, "^[A-Za-z0-9._:-]{1,128}$")) throw new AiAdministrationFailure(503, "AI_ADMIN_NOT_CONFIGURED");
            using var rsa = RSA.Create(); rsa.ImportFromPem(await File.ReadAllTextAsync(keyPath, ct));
            if (rsa.KeySize < 2048) throw new AiAdministrationFailure(503, "AI_ADMIN_NOT_CONFIGURED");
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer, Audience = audience, TokenType = "JWT",
                Claims = new Dictionary<string, object> { ["sub"] = AiEntitlementClient.Subject, ["service"] = AiEntitlementClient.Subject,
                    ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120, ["jti"] = Guid.NewGuid().ToString("D") },
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256)
            });
            var deleting = operation is AiAdminOperation.DeleteProvider or AiAdminOperation.DeleteModel;
            using var request = new HttpRequestMessage(deleting ? HttpMethod.Delete : operation is AiAdminOperation.TestProvider or AiAdminOperation.TestModel or AiAdminOperation.ResetTokens or AiAdminOperation.ResetCache ? HttpMethod.Post : body is null ? HttpMethod.Get : HttpMethod.Put, new Uri(root, $"internal/ai/admin/{path}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Correlation-Id", Regex.IsMatch(correlation, "^[A-Za-z0-9._:-]{1,128}$") ? correlation : Guid.NewGuid().ToString("D"));
            if (deleting) request.Content = JsonContent.Create(new { });
            else if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: Json);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.Content.Headers.ContentType?.MediaType != "application/json") throw new AiAdministrationFailure(503, "AI_ADMIN_INVALID_RESPONSE");
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream(); var block = new byte[4096]; int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                if (buffer.Length + read > 1048576) throw new AiAdministrationFailure(503, "AI_ADMIN_INVALID_RESPONSE");
                buffer.Write(block, 0, read);
            }
            using var json = JsonDocument.Parse(buffer.ToArray());
            if (!response.IsSuccessStatusCode)
            {
                var error = json.RootElement.TryGetProperty("code", out var value) ? value.GetString() : null;
                var status = (int)response.StatusCode;
                // Deployment misconfiguration the administrator must see verbatim.
                if (status == 503 && error == "AI_CREDENTIAL_ENCRYPTION_UNAVAILABLE") throw new AiAdministrationFailure(503, error);
                if (status is 401 or 403 || status >= 500) throw new AiAdministrationFailure(503, "AI_ADMIN_UNAVAILABLE");
                throw new AiAdministrationFailure(status is 400 or 404 or 409 or 422 or 429 ? status : 503,
                    error is not null && Regex.IsMatch(error, "^AI_[A-Z0-9_]{1,100}$") ? error : "AI_ADMIN_REJECTED");
            }
            // Typed allowlists remove unexpected secret-bearing downstream properties.
            var result = json.RootElement.Deserialize(type, Json) ?? throw new JsonException();
            if (result is AiCacheResetResponse cacheReset && body is AiCacheResetCommand cacheBody &&
                (!cacheReset.Cleared || cacheReset.RequestId != cacheBody.RequestId || cacheReset.TenantId != tenant))
                throw new AiAdministrationFailure(503, "AI_ADMIN_INVALID_RESPONSE");
            if (result is AiTokenResetResponse resetResult && body is AiTokenResetCommandBody resetBody
                && (resetResult.RequestId != resetBody.RequestId || resetResult.TenantId != tenant || resetResult.PeriodKind != resetBody.PeriodKind
                    || resetResult.AffectedTenants < 0 || resetResult.ClearedTokens < 0 || resetResult.ResetAt == default))
                throw new AiAdministrationFailure(503, "AI_ADMIN_INVALID_RESPONSE");
            if (result is AiTenantModelPolicy policy && policy.TenantId != tenant || result is AiTokenUsage usage && usage.TenantId != tenant)
                throw new AiAdministrationFailure(503, "AI_ADMIN_INVALID_RESPONSE");
            return result;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new AiAdministrationFailure(503, "AI_ADMIN_UNAVAILABLE"); }
        catch (Exception e) when (e is HttpRequestException or JsonException or CryptographicException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or FormatException)
        { throw new AiAdministrationFailure(503, "AI_ADMIN_UNAVAILABLE"); }
    }
}
