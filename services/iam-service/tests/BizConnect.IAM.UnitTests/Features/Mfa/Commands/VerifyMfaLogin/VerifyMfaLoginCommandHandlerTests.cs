using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.VerifyMfaLogin;

/// <summary>
/// A valid second factor completes the sign-in challenge. Blank or incorrect codes are rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class VerifyMfaLoginCommandHandlerTests
{
    private readonly MfaFlow _f = new();

    [Fact]
    public async Task CodeCompletesSignIn()
    {
        _f.ActiveFactor();
        _f.ChallengeIssued();

        var pair = await _f.VerifyLogin("123456");

        Assert.EndsWith("-otp", pair.AccessToken);
        Assert.Equal(FixedClock.T0, _f.Session.MfaVerifiedAt);
    }

    [Fact]
    public Task WrongCodeIsRejected()
    {
        _f.ActiveFactor();
        _f.ChallengeIssued();
        return Assert.ThrowsAnyAsync<Exception>(() => _f.VerifyLogin("000000"));
    }

    [Fact]
    public Task BlankCodeIsRejected()
    {
        _f.ActiveFactor();
        _f.ChallengeIssued();
        return Assert.ThrowsAnyAsync<Exception>(() => _f.VerifyLogin("   "));
    }
}
