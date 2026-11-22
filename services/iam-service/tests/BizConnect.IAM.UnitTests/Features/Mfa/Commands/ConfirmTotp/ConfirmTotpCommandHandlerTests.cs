using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands.ConfirmTotp;

public sealed class ConfirmTotpCommandHandlerTests
{
    private readonly MfaFlow _f = new();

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

    [Fact]
    public async Task WrongCodeKeepsOldAuthenticator()
    {
        var f = new MfaFlow(recentMfa: true);
        var old = f.ActiveFactor();
        var setup = await f.Setup(reset: true);

        await Expect.Failure(() => f.Confirm(setup.FactorId, "000000", reset: true), "MFA_INVALID_CODE");
        Assert.Equal(MfaFactorStatus.ACTIVE, old.Status);
    }

    [Fact]
    public async Task WrongCodeIsRejected()
    {
        var setup = await _f.Setup();

        await Expect.Failure(() => _f.Confirm(setup.FactorId, "000000"), "MFA_INVALID_CODE");
        Assert.Equal(FixedClock.T0, _f.H.Accounts.States[_f.Id].LastMfaFailureAt);
        Assert.Equal(MfaFactorStatus.PENDING, _f.H.Mfa.Factors.Single().Status);
    }

    [Fact]
    public async Task SetupExpiresAfter15Minutes()
    {
        var setup = await _f.Setup();
        _f.H.Clock.Now = FixedClock.T0.AddMinutes(15);
        _f.Session.IdleExpiresAt = _f.H.Clock.Now.AddMinutes(30);

        await Expect.Failure(() => _f.Confirm(setup.FactorId, "123456"), "MFA_SETUP_NOT_FOUND");
    }

    [Fact]
    public async Task NextWindowCodeIsAccepted()
    {
        var setup = await _f.Setup();

        await _f.Confirm(setup.FactorId, "654321");

        Assert.Equal(MfaFactorStatus.ACTIVE, _f.H.Mfa.Factors.Single().Status);
    }
}
