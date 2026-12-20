using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.VerifyMfaRecovery;

/// <summary>
/// A valid recovery code can complete sign-in. Missing or unknown codes cannot.
/// </summary>
[Trait("Scope", "Core")]
public sealed class VerifyMfaRecoveryCommandHandlerTests
{


    [Fact]
    public Task BlankRecoveryCodeIsRefused()
    {
        var f = new MfaFlow();
        f.ActiveFactor();
        f.ChallengeIssued();
        return Expect.Failure(() => f.VerifyRecovery("   "), "MFA_RECOVERY_CODE_INVALID");
    }

    [Fact]
    public async Task ValidRecoveryCodeCompletesSignIn()
    {
        var f = new MfaFlow();
        var factor = f.ActiveFactor();
        f.RecoveryCode(factor, "RC-1111");
        f.ChallengeIssued();
        var pair = await f.VerifyRecovery("RC-1111");
        Assert.NotNull(pair.AccessToken);
    }

    [Fact]
    public Task UnknownRecoveryCodeIsRejected()
    {
        var f = new MfaFlow();
        f.ActiveFactor();
        f.ChallengeIssued();
        return Expect.Failure(() => f.VerifyRecovery("NOPE-9999"), "MFA_RECOVERY_CODE_INVALID");
    }
}
