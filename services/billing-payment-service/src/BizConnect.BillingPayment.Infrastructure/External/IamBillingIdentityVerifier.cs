using BizConnect.BillingPayment.Application.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Contracts.Iam.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.BillingPayment.Infrastructure.External;
// IAM access tokens contain account/session/security-stamp identifiers, NOT role or scope claims.
// A query selector chooses a context; only IAM's live response grants authority in that context.
// Never cache session/RBAC responses or accept role/identity headers as authorization evidence.
public sealed class IamBillingIdentityVerifier(HttpClient http, IConfiguration configuration, IHttpContextAccessor context) : IBillingIdentityVerifier
{
    public async Task<BillingIdentity?> VerifyAsync(string bearer, CancellationToken ct)
    {
        var issuer = configuration["BillingUserAuthentication:Issuer"];
        var audience = configuration["BillingUserAuthentication:Audience"];
        var kid = configuration["BillingUserAuthentication:KeyId"];
        var pem = configuration["BillingUserAuthentication:PublicKeyPem"];
        var endpoint = configuration["BillingUserAuthentication:IamBaseUrl"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem) || !Uri.TryCreate(endpoint, UriKind.Absolute, out var baseUri) || baseUri.Scheme != "https" || baseUri.AbsolutePath != "/" || baseUri.UserInfo.Length != 0 || baseUri.Query.Length != 0 || baseUri.Fragment.Length != 0)
            throw Unconfigured();
        using var rsa = RSA.Create();
        try
        {
            if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal))
                throw new CryptographicException();
            rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048)
                throw new CryptographicException();
        }
        catch (Exception error)when (error is ArgumentException or CryptographicException)
        {
            throw Unconfigured();
        }

        var validation = await new JsonWebTokenHandler
        {
            MaximumTokenSizeInBytes = 8192
        }.ValidateTokenAsync(bearer, new TokenValidationParameters { RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true, IssuerSigningKey = new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } }, ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = audience, ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30), ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidTypes = ["JWT"], TryAllIssuerSigningKeys = false, IncludeTokenOnFailedValidation = false, LogTokenId = false });
        if (!validation.IsValid || validation.SecurityToken is not JsonWebToken token || token.Kid != kid || !Id(token, "sub", out var accountId) || !Id(token, "sid", out _) || !Id(token, "sst", out _) || !Id(token, "jti", out _) || !token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("nbf", out var begins) || !token.TryGetPayloadValue<long>("exp", out var expires) || begins != issued || expires <= issued || issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 30)
            return null;
        var query = context.HttpContext?.Request.Query;
        var scopeType = query?["iamScopeType"].ToString() ?? "";
        var scopeText = query?["iamScopeId"].ToString() ?? "";
        if (query?["iamScopeType"].Count > 1 || query?["iamScopeId"].Count > 1)
            return null;
        if (scopeType.Length == 0)
            scopeType = "PLATFORM";
        Guid? scopeId = null;
        if (scopeType == "PLATFORM")
        {
            if (scopeText.Length != 0)
                return null;
        }
        else if (scopeType is "TENANT" or "COMPANY" && Guid.TryParse(scopeText, out var selected) && selected != Guid.Empty)
            scopeId = selected;
        else
            return null;
        try
        {
            using var channel = GrpcChannel.ForAddress(baseUri, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var iamClient = new IamAccountService.IamAccountServiceClient(channel);
            var headers = new Metadata
            {
                {
                    "Authorization",
                    $"Bearer {bearer}"}
            };
            var profile = await iamClient.GetAccountProfileAsync(new GetAccountProfileRequest(), headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            if (Guid.Parse(profile.AccountId) != accountId || profile.Status != "ACTIVE" || string.IsNullOrWhiteSpace(profile.EmailVerifiedAt) || !DateTimeOffset.TryParse(profile.EmailVerifiedAt, out _))
                return null;
            var permReq = new GetEffectivePermissionsRequest
            {
                ScopeType = scopeType
            };
            if (scopeId is not null)
                permReq.ScopeId = scopeId.Value.ToString("D");
            var permissions = await iamClient.GetEffectivePermissionsAsync(permReq, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            if (permissions.ScopeType != scopeType || (scopeId is null ? !string.IsNullOrWhiteSpace(permissions.ScopeId) : Guid.Parse(permissions.ScopeId) != scopeId))
                throw Dependency();
            if (permissions.Roles.Count > 1)
                throw Dependency();
            if (permissions.Roles.Count == 0)
                return new(accountId, "", "", scopeType, scopeId);
            var role = permissions.Roles[0];
            var code = role.Code;
            var kind = role.Type;
            if (string.IsNullOrWhiteSpace(code) || code.Length > 100 || kind is not ("SYSTEM" or "CUSTOM"))
                throw Dependency();
            return new(accountId, code, kind, scopeType, scopeId);
        }
        catch (RpcException transportError)when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
        // Fallback to REST
        }
        catch (RpcException error)when (error.StatusCode is StatusCode.Unauthenticated or StatusCode.PermissionDenied)
        {
            return null;
        }
        catch (RpcException)
        {
            throw Dependency();
        }

        try
        {
            using var profile = await Get(baseUri, "api/accounts/me", bearer, ct);
            if (profile is null)
                return null;
            var p = profile.RootElement;
            if (p.GetProperty("accountId").GetGuid() != accountId || p.GetProperty("status").GetString() != "ACTIVE" || p.GetProperty("emailVerifiedAt").ValueKind != JsonValueKind.String || !p.GetProperty("emailVerifiedAt").TryGetDateTimeOffset(out _))
                return null;
            // IAM bearer validation enforces live session, stamp, device revocation and mandatory MFA.
            using var permissions = await Get(baseUri, "api/accounts/me/permissions?scopeType=" + scopeType + (scopeId is null ? "" : "&scopeId=" + scopeId.Value.ToString("D")), bearer, ct);
            if (permissions is null)
                return null;
            var root = permissions.RootElement;
            if (root.GetProperty("scopeType").GetString() != scopeType || (scopeId is null ? root.GetProperty("scopeId").ValueKind != JsonValueKind.Null : root.GetProperty("scopeId").GetGuid() != scopeId))
                throw Dependency();
            var roles = root.GetProperty("roles");
            if (roles.ValueKind != JsonValueKind.Array || roles.GetArrayLength() > 1)
                throw Dependency();
            if (roles.GetArrayLength() == 0)
                return new(accountId, "", "", scopeType, scopeId);
            var role = roles[0];
            var code = role.GetProperty("code").GetString();
            var kind = role.GetProperty("type").GetString();
            if (string.IsNullOrWhiteSpace(code) || code.Length > 100 || kind is not ("SYSTEM" or "CUSTOM"))
                throw Dependency();
            // IAM has no published Billing permission catalog. CUSTOM financial delegation remains denied.
            return new(accountId, code, kind, scopeType, scopeId);
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw Dependency();
        }
        catch (Exception error)when (error is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw Dependency();
        }
    }

    private async Task<JsonDocument?> Get(Uri endpoint, string path, string bearer, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return null;
        if (response.StatusCode != HttpStatusCode.OK)
            throw Dependency();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct), new JsonDocumentOptions { MaxDepth = 16 });
    }

    private static bool Id(JsonWebToken token, string claim, out Guid id)
    {
        id = Guid.Empty;
        return token.TryGetPayloadValue<string>(claim, out var value) && Guid.TryParse(value, out id) && id != Guid.Empty;
    }

    private static BillingException Unconfigured() => new(503, "TRUSTED_IDENTITY_ADAPTER_NOT_CONFIGURED");
    private static BillingException Dependency() => new(503, "IAM_DEPENDENCY_UNAVAILABLE");
}
