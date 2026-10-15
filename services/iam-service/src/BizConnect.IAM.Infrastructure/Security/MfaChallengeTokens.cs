using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>Purpose-bound, short-lived MFA challenges tied to a pending session and current stamp, distinct from bearer access tokens.</summary>
public sealed class MfaChallengeTokens(IRsaSigningKeys keys, JwtOptions jwt, TotpOptions options, TimeProvider clock) : IMfaChallengeTokens
{
    public string Audience => jwt.Audience + ".MfaChallenge";
    public MfaChallengeResult Issue(Guid accountId, Guid sessionId, Guid stamp, string purpose, DateTimeOffset now)
    {
        if (purpose is not ("MFA_VERIFY" or "MFA_ENROLL" or "PASSWORD_CHANGE")) throw new ArgumentException("Unsupported challenge purpose.");
        var expires = now + options.MfaChallengeLifetime;
        var token = new JwtSecurityToken(jwt.Issuer, Audience, new[]
        {
            new Claim("sub", accountId.ToString()), new Claim("sid", sessionId.ToString()), new Claim("sst", stamp.ToString()),
            new Claim("purpose", purpose), new Claim("jti", Guid.NewGuid().ToString()),
            new Claim("iat", now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer64)
        }, now.UtcDateTime, expires.UtcDateTime, new SigningCredentials(keys.PrivateKey, SecurityAlgorithms.RsaSha256));
        return new() { AuthenticationStatus = purpose == "PASSWORD_CHANGE" ? "PASSWORD_CHANGE_REQUIRED" : purpose == "MFA_ENROLL" ? "MFA_ENROLLMENT_REQUIRED" : "MFA_REQUIRED",
            MfaChallengeToken = new JwtSecurityTokenHandler().WriteToken(token), ChallengeExpiresAt = expires,
            AvailableMethods = purpose == "PASSWORD_CHANGE" ? new[] { "PASSWORD_CHANGE" } : purpose == "MFA_ENROLL" ? new[] { "TOTP_ENROLLMENT" } : new[] { "TOTP", "RECOVERY_CODE" } };
    }
    public MfaChallengeIdentity Validate(string token, string purpose)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 8192) throw Invalid();
        try
        {
            var principal = new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateToken(token, new TokenValidationParameters
            {
                ValidIssuer = jwt.Issuer, ValidAudience = Audience, ValidateIssuer = true, ValidateAudience = true,
                ValidateIssuerSigningKey = true, RequireSignedTokens = true, RequireExpirationTime = true, ValidateLifetime = true,
                ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 }, ClockSkew = TimeSpan.Zero,
                IssuerSigningKeyResolver = (_, _, kid, _) => kid == jwt.KeyId ? new[] { keys.PublicKey } : Array.Empty<SecurityKey>(),
                LifetimeValidator = (nbf, exp, _, _) => nbf is not null && exp is not null && nbf <= exp &&
                    nbf <= clock.GetUtcNow().UtcDateTime && exp > clock.GetUtcNow().UtcDateTime
            }, out _);
            if (principal.FindFirstValue("purpose") != purpose || !Guid.TryParse(principal.FindFirstValue("sub"), out var account) ||
                !Guid.TryParse(principal.FindFirstValue("sid"), out var session) || !Guid.TryParse(principal.FindFirstValue("sst"), out var stamp)) throw Invalid();
            return new(account, session, stamp, purpose);
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException) { throw Invalid(); }
    }
    private static IamException Invalid() => new("MFA_CHALLENGE_INVALID", ErrorKind.Unauthorized);
}
