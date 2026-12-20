using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.Auth;

/// <summary>Rules for validating IAM-issued user access tokens. Defaults match every service's IAM access-token
/// contract; a copy that enforced fewer rules passes the matching option (e.g. <see cref="MaximumLifetime"/> = null).</summary>
public sealed class IamUserTokenValidationOptions
{
    /// <summary>Configuration section prefix holding Issuer, Audience, KeyId and PublicKeyPem
    /// (e.g. "B2BUserAuthentication", "InsightsUserAuthentication", "CompanyUserAuthentication", "BillingUserAuthentication").</summary>
    public string Section { get; init; } = "";

    /// <summary>Upper bound on exp - iat. Some copies never enforced one; null keeps that behaviour.</summary>
    public TimeSpan? MaximumLifetime { get; init; } = TimeSpan.FromHours(1);

    /// <summary>Clock skew allowed by lifetime validation.</summary>
    public TimeSpan ClockSkew { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>How far in the future iat (and therefore nbf) may be.</summary>
    public TimeSpan MaximumIssuedInFuture { get; init; } = TimeSpan.FromSeconds(30);

    public int MaximumTokenSizeInBytes { get; init; } = 8192;

    /// <summary>Exception factory used when the trust configuration or the configured public key is missing or invalid.
    /// The caller supplies its own exception type, status and code.</summary>
    public Func<Exception> Unconfigured { get; init; } = () => new InvalidOperationException("IAM token trust is not configured.");
}

/// <summary>Shared validation of IAM-issued RS256 user access tokens: signature, issuer, audience, lifetime and the IAM
/// claim contract. The parsed public key is cached per configuration section and PEM text, like the service-token key
/// cache; the caller maps the <c>null</c> result to its own 401/403/503 error.</summary>
public static class IamUserTokenValidator
{
    private sealed record KeyEntry(string Pem, RSAParameters Parameters);

    private static readonly ConcurrentDictionary<string, KeyEntry> Keys = new(StringComparer.Ordinal);

    /// <summary>Validates the token and its claim contract. Returns the account id from <c>sub</c>, or null when the
    /// token is not valid for this trust configuration. Throws the exception from
    /// <see cref="IamUserTokenValidationOptions.Unconfigured"/> when the trust configuration or configured public key is
    /// missing or invalid. Does not check the cancellation token (callers that did so keep doing it themselves).</summary>
    public static async Task<Guid?> ValidateAsync(string token, IConfiguration configuration, IamUserTokenValidationOptions options, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(options);
        var issuer = configuration[options.Section + ":Issuer"];
        var audience = configuration[options.Section + ":Audience"];
        var kid = configuration[options.Section + ":KeyId"];
        var pem = configuration[options.Section + ":PublicKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(kid) || string.IsNullOrWhiteSpace(pem))
            throw options.Unconfigured();
        RSAParameters parameters;
        try
        {
            parameters = KeyParameters(options.Section, pem);
        }
        catch (Exception error) when (error is ArgumentException or CryptographicException)
        {
            throw options.Unconfigured();
        }

        var result = await new JsonWebTokenHandler { MaximumTokenSizeInBytes = options.MaximumTokenSizeInBytes }.ValidateTokenAsync(token, new TokenValidationParameters
        {
            RequireSignedTokens = true, RequireExpirationTime = true, ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(parameters) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } },
            ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = audience,
            ValidateLifetime = true, ClockSkew = options.ClockSkew, ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidTypes = ["JWT"], TryAllIssuerSigningKeys = false, IncludeTokenOnFailedValidation = false, LogTokenId = false
        });
        return result.IsValid && result.SecurityToken is JsonWebToken validated && validated.Kid == kid
            ? ValidateClaims(validated, kid, options)
            : null;
    }

    /// <summary>Checks the IAM access-token claim contract on a token whose signature was already validated (for example
    /// by JwtBearer): kid equals the configured key id, sub/sid/sst/jti are non-empty GUIDs, iat equals nbf, exp is after
    /// iat, lifetime is within <see cref="IamUserTokenValidationOptions.MaximumLifetime"/> and iat is not ahead of now.
    /// Returns the account id from <c>sub</c>, or null when the token does not satisfy the contract.</summary>
    public static Guid? ValidateClaims(JsonWebToken token, string expectedKeyId, IamUserTokenValidationOptions options)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(options);
        if (token.Kid != expectedKeyId ||
            !Id(token, "sub", out var account) || !Id(token, "sid", out _) || !Id(token, "sst", out _) || !Id(token, "jti", out _) ||
            !token.TryGetPayloadValue<long>("iat", out var issued) || !token.TryGetPayloadValue<long>("nbf", out var begins) ||
            !token.TryGetPayloadValue<long>("exp", out var expires) || begins != issued || expires <= issued ||
            (options.MaximumLifetime is { } maximum && expires - issued > (long)maximum.TotalSeconds) ||
            issued > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + (long)options.MaximumIssuedInFuture.TotalSeconds)
            return null;
        return account;
    }

    private static bool Id(JsonWebToken token, string name, out Guid id)
    {
        id = Guid.Empty;
        return token.TryGetPayloadValue<string>(name, out var text) && Guid.TryParse(text, out id) && id != Guid.Empty;
    }

    private static RSAParameters KeyParameters(string section, string pem)
    {
        if (Keys.TryGetValue(section, out var cached) && string.Equals(cached.Pem, pem, StringComparison.Ordinal))
            return cached.Parameters;
        if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal))
            throw new CryptographicException();
        using var rsa = RSA.Create();
        rsa.ImportFromPem(pem);
        if (rsa.KeySize < 2048)
            throw new CryptographicException();
        var parameters = rsa.ExportParameters(false);
        Keys[section] = new KeyEntry(pem, parameters);
        return parameters;
    }
}
