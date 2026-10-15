using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Infrastructure.Security;
using BizConnect.IAM.IntegrationTests.Accounts;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authentication;

// Cryptographic adapter regression: no host, database, schema or network is used.
public sealed class InitialPasswordChallengeTests
{
    [Fact]
    public void Initial_password_challenge_is_signed_short_lived_and_cannot_be_used_for_MFA()
    {
        using var keys = new TestSigningKeys();
        var clock = new TestClock();
        var jwt = new JwtOptions { Issuer = "https://iam.test", Audience = "bizconnect.test", KeyId = "test-key" };
        var tokens = new MfaChallengeTokens(keys, jwt, new(), clock);
        var account = Guid.NewGuid(); var session = Guid.NewGuid(); var stamp = Guid.NewGuid();
        var issued = tokens.Issue(account, session, stamp, "PASSWORD_CHANGE", clock.GetUtcNow());
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", issued.AuthenticationStatus);
        Assert.Throws<SecurityTokenInvalidAudienceException>(() => new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateToken(
            issued.MfaChallengeToken, new TokenValidationParameters { ValidIssuer = jwt.Issuer, ValidAudience = jwt.Audience,
                IssuerSigningKey = keys.PublicKey, ValidateLifetime = false, ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 } }, out _));
        var identity = tokens.Validate(issued.MfaChallengeToken, "PASSWORD_CHANGE");
        Assert.Equal(account, identity.AccountId); Assert.Equal(session, identity.SessionId); Assert.Equal(stamp, identity.SecurityStamp);
        Assert.Throws<IamException>(() => tokens.Validate(issued.MfaChallengeToken, "MFA_ENROLL"));
        Assert.Throws<IamException>(() => tokens.Validate(issued.MfaChallengeToken, "MFA_VERIFY"));
        var mfa = tokens.Issue(account, session, stamp, "MFA_ENROLL", clock.GetUtcNow());
        Assert.Throws<IamException>(() => tokens.Validate(mfa.MfaChallengeToken, "PASSWORD_CHANGE"));
        var parts = issued.MfaChallengeToken.Split('.');
        parts[1] = parts[1][..^1] + (parts[1][^1] == 'A' ? "B" : "A");
        Assert.Throws<IamException>(() => tokens.Validate(string.Join('.', parts), "PASSWORD_CHANGE"));
        clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Throws<IamException>(() => tokens.Validate(issued.MfaChallengeToken, "PASSWORD_CHANGE"));
    }
    [Fact]
    public void Operator_password_uses_the_existing_salted_adaptive_IAM_hasher()
    {
        var hasher = new AccountPasswordHasher(Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));
        const string password = "Operator-HashSample42!";
        var first = hasher.HashPassword(password); var second = hasher.HashPassword(password);
        Assert.NotEqual(first, second); Assert.DoesNotContain(password, first);
        Assert.Equal("ASPNETCORE_IDENTITY_PBKDF2_V3", hasher.Algorithm);
        Assert.Equal(PasswordVerification.Success, hasher.Verify(first, password));
        Assert.Equal(PasswordVerification.Failed, hasher.Verify(first, password + "wrong"));
    }
}
