using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Mfa;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>
/// Step-up proofs are signed with the access-token key but carry their own audience and token type, and no security
/// stamp, so no service can accept one as an access token. Consumers check the subject, the purpose and the 5-minute expiry.
/// </summary>
public sealed class JwtStepUpTokenService(IRsaSigningKeys keys, JwtOptions options) : IStepUpTokenService
{
    public const string Audience = "bizconnect-step-up";
    public const string TokenType = "step-up+jwt";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public StepUpResult Issue(Guid accountId, Guid sessionId, string purpose, bool mfa, DateTimeOffset now)
    {
        var issued = now.ToUnixTimeSeconds();
        var expires = now + Lifetime;
        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = Audience,
            TokenType = TokenType,
            SigningCredentials = new(keys.PrivateKey, SecurityAlgorithms.RsaSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = accountId.ToString("D"),
                ["sid"] = sessionId.ToString("D"),
                ["purpose"] = purpose,
                ["amr"] = mfa ? new[] { "pwd", "mfa" } : new[] { "pwd" },
                ["jti"] = Guid.NewGuid().ToString("D"),
                ["iat"] = issued,
                ["nbf"] = issued,
                ["exp"] = expires.ToUnixTimeSeconds()
            }
        });
        return new StepUpResult { Token = token, ExpiresAt = DateTimeOffset.FromUnixTimeSeconds(expires.ToUnixTimeSeconds()) };
    }
}
