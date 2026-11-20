using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.DisableTotp;

public sealed class DisableTotpCommandHandlerTests
{


    [Fact]
    public Task StaleMfaMustBeRechecked()
    {
        var f = new MfaFlow();
        f.Session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-11);
        f.ActiveFactor();
        return Expect.Failure(() => f.Disable(), "MFA_REAUTHENTICATION_REQUIRED");
    }
}
