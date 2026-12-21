using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.ConfirmTotp;

/// <summary>
/// Replace the previous authenticator only after a valid confirmation code.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ConfirmTotpCommandHandlerTests
{

    [Trait("Type", "N")]
    [Fact]
    public async Task ResetReplacesAuthenticator()
    {
        var f = new MfaFlow(recentMfa: true);
        var old = f.ActiveFactor();

        var setup = await f.Setup(reset: true);
        await f.Confirm(setup.FactorId, "654321", reset: true);

        Assert.Equal(MfaFactorStatus.REVOKED, old.Status);
        Assert.Equal(MfaFactorStatus.ACTIVE, f.H.Mfa.Factors.Single(x => x.FactorId == setup.FactorId).Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task WrongCodeKeepsOldAuthenticator()
    {
        var f = new MfaFlow(recentMfa: true);
        var old = f.ActiveFactor();
        var setup = await f.Setup(reset: true);

        await Expect.Failure(() => f.Confirm(setup.FactorId, "000000", reset: true), "MFA_INVALID_CODE");
        Assert.Equal(MfaFactorStatus.ACTIVE, old.Status);
    }
}
