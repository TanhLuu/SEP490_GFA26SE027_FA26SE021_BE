using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.DisableTotp;

/// <summary>
/// Disabling an active factor requires recent MFA verification.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DisableTotpCommandHandlerTests
{


    [Trait("Type", "A")]
    [Fact]
    public Task StaleMfaMustBeRechecked()
    {
        var f = new MfaFlow();
        f.Session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-11);
        f.ActiveFactor();
        return Expect.Failure(() => f.Disable(), "MFA_REAUTHENTICATION_REQUIRED");
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RecentMfaDisablesActiveFactor()
    {
        var f = new MfaFlow(recentMfa: true);
        f.ActiveFactor();
        await f.Disable();
        Assert.NotEqual(BizConnect.IAM.Domain.Enums.MfaFactorStatus.ACTIVE, f.H.Mfa.Factors.Single().Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task NoActiveFactorIsRejected()
    {
        var f = new MfaFlow(recentMfa: true);
        return Assert.ThrowsAnyAsync<Exception>(() => f.Disable());
    }
}
