using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>Bounded JWT lifetime, issuer/audience and external RSA key locations; no key material belongs in this file.</summary>
public sealed class JwtOptions
{
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string KeyId { get; set; } = "";
    public string PrivateKeyPath { get; set; } = "";
    public string PublicKeyPath { get; set; } = "";
    public string DevelopmentKeyDirectory { get; set; } = "";
    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);
    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromSeconds(30);
}
/// <summary>Validated matching signing/verification keys; implementations must fail closed on absent or invalid material.</summary>
public interface IRsaSigningKeys
{
    RsaSecurityKey PrivateKey { get; }
    RsaSecurityKey PublicKey { get; }
}
/// <summary>Loads externally provisioned RSA keys, checks strength and correspondence, and sanitizes configuration failures.</summary>
public sealed class FileRsaSigningKeys : IRsaSigningKeys, IDisposable
{
    private readonly RSA _private = RSA.Create();
    private readonly RSA _public = RSA.Create();
    public RsaSecurityKey PrivateKey { get; }
    public RsaSecurityKey PublicKey { get; }
    public FileRsaSigningKeys(JwtOptions options)
    {
        try
        {
            _private.ImportFromPem(File.ReadAllText(options.PrivateKeyPath));
            _public.ImportFromPem(File.ReadAllText(options.PublicKeyPath));
            if (_private.KeySize < 2048 || _public.KeySize < 2048 ||
                !_private.ExportSubjectPublicKeyInfo().SequenceEqual(_public.ExportSubjectPublicKeyInfo()))
                throw new CryptographicException();
            // Also reject a public-only PEM accidentally configured as the signing key.
            _private.SignData(new byte[] { 1 }, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            PrivateKey = new RsaSecurityKey(_private) { KeyId = options.KeyId };
            PublicKey = new RsaSecurityKey(_public) { KeyId = options.KeyId };
        }
        catch
        {
            Dispose();
            throw new InvalidOperationException("JWT RSA key configuration is missing or invalid.");
        }
    }
    public void Dispose() { _private.Dispose(); _public.Dispose(); }
}
public sealed class AuthenticationStartup(IRsaSigningKeys keys, IDummyPasswordVerifier dummy) : IHostedService
{
    public Task StartAsync(CancellationToken ct) { _ = keys.PublicKey; dummy.Verify("startup-work-factor-check"); return Task.CompletedTask; }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
/// <summary>Issues RS256 access tokens without storing JWT strings or embedding mutable permission lists.</summary>
/// <remarks>The sst claim is compared with live security state; signature validity alone cannot revive a revoked session.</remarks>
public sealed class JwtAccessTokenService(IRsaSigningKeys keys, JwtOptions options) : IAccessTokenService
{
    public AccessTokenResult Issue(Guid accountId, Guid sessionId, Guid stamp, DateTimeOffset now, string? secondFactor = null)
    {
        var expires = now + options.AccessTokenLifetime;
        var claims = new List<Claim> { new Claim("sub", accountId.ToString()), new Claim("sid", sessionId.ToString()),
                new Claim("sst", stamp.ToString()), new Claim("jti", Guid.NewGuid().ToString()),
                new Claim("iat", now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
                new Claim("amr", "pwd"), new Claim("mfa", secondFactor is null ? "false" : "true", ClaimValueTypes.Boolean) };
        if (secondFactor is not null) claims.Add(new Claim("amr", secondFactor));
        var token = new JwtSecurityToken(options.Issuer, options.Audience, claims, now.UtcDateTime, expires.UtcDateTime,
            new SigningCredentials(keys.PrivateKey, SecurityAlgorithms.RsaSha256));
        return new AccessTokenResult { Token = new JwtSecurityTokenHandler().WriteToken(token), ExpiresAt = expires };
    }
}
