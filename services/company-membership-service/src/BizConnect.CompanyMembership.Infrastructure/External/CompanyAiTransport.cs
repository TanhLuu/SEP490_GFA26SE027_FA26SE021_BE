using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Infrastructure.External;
internal static class CompanyAiTransport
{
    public static HttpRequestMessage Request(IConfiguration config, IHostEnvironment environment, TimeProvider clock, Guid tenant, string path, HttpContent content)
    {
        var local = environment.IsDevelopment() && config.GetValue<bool>("AiContext:AllowLocalHttp");
        if (!Uri.TryCreate(config["AiContext:BaseUrl"], UriKind.Absolute, out var root) || !string.Equals(root.Authority, config["AiContext:AllowedAuthority"], StringComparison.OrdinalIgnoreCase) || root.AbsolutePath != "/" || root.UserInfo.Length != 0 || root.Query.Length != 0 || root.Fragment.Length != 0 || (root.Scheme != "https" && !(root.Scheme == "http" && local && (root.IsLoopback || root.Host == "ai-service"))))
            throw new BusinessException(503, "AI_SYNC_NOT_CONFIGURED");
        try
        {
            using var rsa = RSA.Create();
            var pem = config["AiServiceAuthentication:PrivateKeyPem"];
            var issuer = config["AiServiceAuthentication:Issuer"];
            var audience = config["AiServiceAuthentication:Audience"];
            var kid = config["AiServiceAuthentication:KeyId"];
            if (new[]
            {
                pem,
                issuer,
                audience,
                kid
            }.Any(string.IsNullOrWhiteSpace))
                throw new BusinessException(503, "AI_SYNC_NOT_CONFIGURED");
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048)
                throw new BusinessException(503, "AI_SYNC_NOT_CONFIGURED");
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            var token = new JsonWebTokenHandler
            {
                SetDefaultTimesOnTokenCreation = false
            }.CreateToken(new SecurityTokenDescriptor { Issuer = issuer, Audience = audience, TokenType = "JWT", Claims = new Dictionary<string, object> { ["sub"] = "company-membership-service", ["service"] = "company-membership-service", ["tenant_id"] = tenant.ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120, ["jti"] = Guid.NewGuid().ToString("D") }, SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, SecurityAlgorithms.RsaSha256) });
            var request = new HttpRequestMessage(HttpMethod.Post, new Uri(root, "internal/ai/" + path))
            {
                Content = content
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
            return request;
        }
        catch (Exception error)when (error is ArgumentException or CryptographicException or SecurityTokenException)
        {
            throw new BusinessException(503, "AI_SYNC_NOT_CONFIGURED");
        }
    }

    public static async Task ErrorAsync(HttpResponseMessage response, string fallback, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
            return;
        var code = fallback;
        int? maximum = null;
        if (response.Content.Headers.ContentType?.MediaType == "application/json")
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            if (document.RootElement.TryGetProperty("code", out var value) && value.GetString()is { } known && new[]
            {
                "AI_DOCUMENT_FILE_TOO_LARGE",
                "AI_DOCUMENT_UNSUPPORTED_TYPE",
                "AI_DOCUMENT_INVALID_FILE",
                "AI_DOCUMENT_INVALID_ENCODING",
                "AI_DOCUMENT_UNSUPPORTED_STRUCTURE",
                "AI_DOCUMENT_TEXT_NOT_FOUND",
                "AI_DOCUMENT_EXTRACTION_FAILED",
                "AI_DOCUMENT_ARCHIVE_UNSAFE",
                "AI_CONTEXT_DOCUMENT_TOO_LARGE",
                "AI_DOCUMENT_TOO_MANY_PAGES",
                "AI_CONTEXT_VERSION_CONFLICT",
                "AI_ENTITLEMENT_REQUIRED",
                "AI_ENTITLEMENT_EXPIRED",
                "AI_ENTITLEMENT_DENIED",
                "AI_QUESTION_TOO_LONG",
                "AI_ASSISTANT_VIETNAMESE_REQUIRED",
                "AI_ASSISTANT_SENSITIVE_REQUEST",
                "AI_BUSY",
                "AI_RATE_LIMITED",
                "AI_USAGE_POLICY_NOT_CONFIGURED",
                "AI_USAGE_LIMIT_NOT_CONFIGURED",
                "AI_MODEL_NOT_CONFIGURED",
                "AI_PROVIDER_TIMEOUT",
                "AI_PROVIDER_UNAVAILABLE",
                "AI_PROVIDER_DISABLED",
                "AI_CONTEXT_PERSISTENCE_UNAVAILABLE",
                "AI_CONTEXT_NOT_FOUND",
                "AI_ASSISTANT_INVALID_RESPONSE",
                "AI_OUTPUT_TRUNCATED",
                "AI_CONVERSATION_NOT_FOUND",
                "AI_CONVERSATION_INACTIVE",
                "AI_CONVERSATION_EXPIRED",
                "AI_IDEMPOTENCY_CONFLICT",
                "AI_CONVERSATION_MESSAGE_LIMIT_REACHED"
            }.Contains(known))
                code = known;
            if (code == "AI_QUESTION_TOO_LONG" && document.RootElement.TryGetProperty("max_question_chars", out var max) && max.TryGetInt32(out var n) && n > 0)
                maximum = n;
        }

        var status = response.StatusCode switch
        {
            System.Net.HttpStatusCode.BadRequest => 400,
            System.Net.HttpStatusCode.Forbidden => 403,
            System.Net.HttpStatusCode.Conflict => 409,
            System.Net.HttpStatusCode.NotFound => 404,
            System.Net.HttpStatusCode.RequestEntityTooLarge => 413,
            System.Net.HttpStatusCode.UnsupportedMediaType => 415,
            System.Net.HttpStatusCode.UnprocessableEntity => 422,
            System.Net.HttpStatusCode.TooManyRequests => 429,
            _ => 503
        };
        throw new BusinessException(status, code, maximum);
    }
}
