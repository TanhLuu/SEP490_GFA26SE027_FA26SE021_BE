using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.VerifyMfaLogin;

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
}
