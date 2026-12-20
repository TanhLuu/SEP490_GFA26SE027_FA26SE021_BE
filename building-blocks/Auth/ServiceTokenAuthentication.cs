using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.Auth;

/// <summary>How a signed claim in a machine token is checked and, when bound, what it becomes on the caller's identity.</summary>
public enum ServiceTokenBindingKind
{
    /// <summary>A non-empty GUID claim; the output claim (when set) carries its canonical "D" form.</summary>
    Guid,
    /// <summary><c>PLATFORM</c> or a non-empty GUID; the output claim (when set) carries the raw signed value.</summary>
    TenantOrPlatform,
    /// <summary>An optional tenant GUID; a present value must be a non-empty GUID. When absent the request is rejected
    /// unless <see cref="ServiceTokenAuthenticationOptions.RequireTenant"/> is false.</summary>
    OptionalTenant,
    /// <summary>A non-empty GUID that must equal the route value <c>id</c>; no output claim.</summary>
    RouteResourceId,
    /// <summary>A GET request with exactly one <c>search</c> query value whose SHA-256 (upper-case hex) must equal the
    /// signed claim; no output claim.</summary>
    QuerySearchHash
}

/// <summary>One signed binding claim required on a machine token.</summary>
public sealed class ServiceTokenBinding
{
    /// <summary>The signed claim name in the token.</summary>
    public string SourceClaim { get; init; } = "";
    /// <summary>The claim added to the authenticated identity, or null when the binding is only checked.</summary>
    public string? OutputClaim { get; init; }
    public ServiceTokenBindingKind Kind { get; init; }
    /// <summary>Failure message for this binding; falls back to <see cref="ServiceTokenAuthenticationOptions.BindingFailureMessage"/>.</summary>
    public string? FailureMessage { get; init; }
}

/// <summary>Trust settings for one service-to-service RS256 machine-token scheme.</summary>
public sealed class ServiceTokenAuthenticationOptions : AuthenticationSchemeOptions
{
    /// <summary>Configuration section holding <c>Issuer</c>, <c>KeyId</c> and <c>PublicKeyPem</c>.</summary>
    public string Section { get; set; } = "";
    /// <summary>This service's audience in the incoming token.</summary>
    public string Audience { get; set; } = "";
    /// <summary>The only accepted calling service (<c>sub</c> and <c>service</c>).</summary>
    public string Subject { get; set; } = "";
    /// <summary>The accepted scope, used when <see cref="ScopeSelector"/> is not set.</summary>
    public string Scope { get; set; } = "";
    /// <summary>When true, the token scope is a space-separated list that must contain <see cref="Scope"/>;
    /// otherwise the token scope must equal it exactly.</summary>
    public bool ScopeIsSpaceSeparatedList { get; set; }
    /// <summary>Selects the accepted scope per request (e.g. one scope for a lookup path, another otherwise).</summary>
    public Func<HttpContext, string>? ScopeSelector { get; set; }
    /// <summary>Adds the <c>scope</c> claim with the accepted scope to the identity.</summary>
    public bool EmitScopeClaim { get; set; } = true;
    /// <summary>Signed bindings required on every request, in order.</summary>
    public IList<ServiceTokenBinding> Bindings { get; } = [];
    /// <summary>Selects the signed bindings per request (e.g. tenant for one path, company for another).</summary>
    public Func<HttpContext, IEnumerable<ServiceTokenBinding>>? BindingSelector { get; set; }
    /// <summary>Fixed claims added to every authenticated caller of this scheme, e.g. a producer name.</summary>
    public IList<KeyValuePair<string, string>> Claims { get; } = [];
    /// <summary>When true, a token without the optional tenant binding is rejected.</summary>
    public bool RequireTenant { get; set; } = true;
    public string InvalidHeaderMessage { get; set; } = "Invalid service authentication.";
    public string TrustNotConfiguredMessage { get; set; } = "Invalid service authentication.";
    public string InvalidTrustMessage { get; set; } = "Invalid service trust.";
    public string InvalidTokenMessage { get; set; } = "Invalid service authentication.";
    public string BindingFailureMessage { get; set; } = "Invalid service authentication.";
    /// <summary>Optional log template (with <c>{ErrorType}</c>) written when token validation itself fails.</summary>
    public string? InvalidTokenLogTemplate { get; set; }
    /// <summary>When set, missing/invalid trust configuration throws this exception instead of failing authentication
    /// (used by IAM, which reports the misconfiguration as an unavailable dependency).</summary>
    public Func<Exception>? TrustFailureException { get; set; }
}

/// <summary>Process-wide cache of parsed service-token public keys, keyed by configuration section and PEM text.</summary>
public static class ServiceTokenKeyCache
{
    private sealed record Entry(string Pem, RSAParameters Parameters);

    private static readonly ConcurrentDictionary<string, Entry> Entries = new(StringComparer.Ordinal);

    /// <summary>Parses <paramref name="pem"/> once and reuses the key material until the configured PEM text changes.</summary>
    public static RSAParameters GetParameters(string section, string pem)
    {
        if (Entries.TryGetValue(section, out var cached) && string.Equals(cached.Pem, pem, StringComparison.Ordinal))
            return cached.Parameters;
        var parameters = Parse(pem);
        Entries[section] = new Entry(pem, parameters);
        return parameters;
    }

    private static RSAParameters Parse(string pem)
    {
        if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal))
            throw new CryptographicException();
        using var rsa = RSA.Create();
        rsa.ImportFromPem(pem);
        if (rsa.KeySize < 2048)
            throw new CryptographicException();
        return rsa.ExportParameters(false);
    }
}

/// <summary>Shared validation of inbound service-to-service RS256 machine tokens.</summary>
public static class ServiceTokenAuthenticationCore
{
    private const string BearerPrefix = "Bearer ";

    public static async Task<AuthenticateResult> AuthenticateAsync(HttpContext context, IConfiguration configuration,
        ServiceTokenAuthenticationOptions options, string schemeName, ILogger? logger)
    {
        var headers = context.Request.Headers.Authorization;
        if (headers.Count == 0)
            return AuthenticateResult.NoResult();
        if (headers.Count != 1 || !headers[0]!.StartsWith(BearerPrefix, StringComparison.Ordinal) || headers[0]!.Length > 8199)
            return AuthenticateResult.Fail(options.InvalidHeaderMessage);

        var issuer = configuration[$"{options.Section}:Issuer"];
        var kid = configuration[$"{options.Section}:KeyId"];
        var pem = configuration[$"{options.Section}:PublicKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem)
            || string.IsNullOrWhiteSpace(options.Audience) || string.IsNullOrWhiteSpace(options.Subject)
            || (options.ScopeSelector is null && string.IsNullOrWhiteSpace(options.Scope)))
        {
            if (options.TrustFailureException is { } trustFailure)
                throw trustFailure();
            return AuthenticateResult.Fail(options.TrustNotConfiguredMessage);
        }

        RSAParameters keyParameters;
        try
        {
            keyParameters = ServiceTokenKeyCache.GetParameters(options.Section, pem);
        }
        catch (Exception error) when (error is ArgumentException or CryptographicException)
        {
            if (options.TrustFailureException is { } trustFailure)
                throw trustFailure();
            return AuthenticateResult.Fail(options.InvalidTrustMessage);
        }

        var expectedScope = options.ScopeSelector?.Invoke(context) ?? options.Scope;
        var result = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = 8192 }.ValidateTokenAsync(headers[0]![7..], new()
        {
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(keyParameters)
            {
                KeyId = kid,
                CryptoProviderFactory = new() { CacheSignatureProviders = false }
            },
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidTypes = ["JWT"],
            TryAllIssuerSigningKeys = false,
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = options.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15),
            IncludeTokenOnFailedValidation = false
        });

        if (!result.IsValid)
        {
            if (options.InvalidTokenLogTemplate is { } template && logger is not null)
                logger.LogWarning(template, result.Exception?.GetType().Name ?? "ValidationFailed");
            return AuthenticateResult.Fail(options.InvalidTokenMessage);
        }

        if (result.SecurityToken is not JsonWebToken token || token.Kid != kid
            || token.Subject != options.Subject || !token.TryGetPayloadValue<string>("service", out var service) || service != token.Subject
            || token.TryGetPayloadValue<string>("sid", out _) || token.TryGetPayloadValue<string>("sst", out _)
            || !token.TryGetPayloadValue<string>("scope", out var scope) || !ScopeMatches(scope, expectedScope, options.ScopeIsSpaceSeparatedList)
            || !token.TryGetPayloadValue<string>("jti", out var jti) || !Guid.TryParse(jti, out var id) || id == Guid.Empty
            || !token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("nbf", out var begins)
            || !token.TryGetPayloadValue<long>("exp", out var expires) || issued != begins || expires <= issued || expires - issued > 300
            || issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 15)
            return AuthenticateResult.Fail(options.InvalidTokenMessage);

        List<Claim> claims = [new("sub", service)];
        if (options.EmitScopeClaim)
            claims.Add(new("scope", expectedScope));

        var bindings = options.BindingSelector?.Invoke(context) ?? options.Bindings;
        foreach (var binding in bindings)
        {
            var failureMessage = binding.FailureMessage ?? options.BindingFailureMessage;
            switch (binding.Kind)
            {
                case ServiceTokenBindingKind.Guid:
                    if (!token.TryGetPayloadValue<string>(binding.SourceClaim, out var rawId) || !Guid.TryParse(rawId, out var boundId) || boundId == Guid.Empty)
                        return AuthenticateResult.Fail(failureMessage);
                    if (binding.OutputClaim is { } guidOutput)
                        claims.Add(new(guidOutput, boundId.ToString("D")));
                    break;
                case ServiceTokenBindingKind.TenantOrPlatform:
                    if (!token.TryGetPayloadValue<string>(binding.SourceClaim, out var rawTenant)
                        || (rawTenant != "PLATFORM" && (!Guid.TryParse(rawTenant, out var tenantId) || tenantId == Guid.Empty)))
                        return AuthenticateResult.Fail(failureMessage);
                    if (binding.OutputClaim is { } tenantOutput)
                        claims.Add(new(tenantOutput, rawTenant));
                    break;
                case ServiceTokenBindingKind.OptionalTenant:
                    if (token.TryGetClaim(binding.SourceClaim, out _))
                    {
                        if (!token.TryGetPayloadValue<string>(binding.SourceClaim, out var rawOptionalTenant)
                            || !Guid.TryParse(rawOptionalTenant, out var optionalTenantId) || optionalTenantId == Guid.Empty)
                            return AuthenticateResult.Fail(failureMessage);
                        if (binding.OutputClaim is { } optionalOutput)
                            claims.Add(new(optionalOutput, optionalTenantId.ToString("D")));
                    }
                    else if (options.RequireTenant)
                    {
                        return AuthenticateResult.Fail(failureMessage);
                    }
                    break;
                case ServiceTokenBindingKind.RouteResourceId:
                    if (!token.TryGetPayloadValue<string>(binding.SourceClaim, out var rawResource) || !Guid.TryParse(rawResource, out var resourceId) || resourceId == Guid.Empty
                        || !Guid.TryParse(context.Request.RouteValues["id"]?.ToString(), out var requested) || requested != resourceId)
                        return AuthenticateResult.Fail(failureMessage);
                    break;
                case ServiceTokenBindingKind.QuerySearchHash:
                    var query = context.Request.Query["search"];
                    var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(query.ToString())));
                    if (!string.Equals(context.Request.Method, "GET", StringComparison.Ordinal) || query.Count != 1
                        || !token.TryGetPayloadValue<string>(binding.SourceClaim, out var signedHash) || signedHash != hash)
                        return AuthenticateResult.Fail(failureMessage);
                    break;
                default:
                    return AuthenticateResult.Fail(failureMessage);
            }
        }

        claims.AddRange(options.Claims.Select(claim => new Claim(claim.Key, claim.Value)));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, schemeName)), schemeName));
    }

    private static bool ScopeMatches(string scope, string expected, bool spaceSeparatedList)
        => spaceSeparatedList ? scope.Split(' ').Contains(expected) : scope == expected;
}

/// <summary>Authentication handler for one inbound machine-token scheme; configure with
/// <see cref="ServiceTokenAuthenticationOptions"/> through <c>AddScheme</c>.</summary>
public sealed class ServiceTokenAuthentication(IOptionsMonitor<ServiceTokenAuthenticationOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration) : AuthenticationHandler<ServiceTokenAuthenticationOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        => ServiceTokenAuthenticationCore.AuthenticateAsync(Context, configuration, Options, Scheme.Name, Logger);
}
