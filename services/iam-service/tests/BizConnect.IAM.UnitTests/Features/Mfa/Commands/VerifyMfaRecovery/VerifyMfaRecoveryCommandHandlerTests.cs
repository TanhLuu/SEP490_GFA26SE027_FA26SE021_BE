using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.VerifyMfaRecovery;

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
}
