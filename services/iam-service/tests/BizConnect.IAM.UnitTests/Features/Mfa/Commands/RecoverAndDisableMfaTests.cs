using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands;

public sealed class RecoverAndDisableMfaTests
{
    [Fact, UnitCase("FN-004-02", "UTCID03", "B", Pre = "Last MFA check 11 minutes ago (window 10 min)", Input = "disable with password", Return = "Stays ACTIVE",
        Exception = "IamException MFA_REAUTHENTICATION_REQUIRED")]
    public Task FN004_02_UTCID03_StaleMfaMustBeRechecked()
    {
        var f = new MfaFlow();
        f.Session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-11);
        f.ActiveFactor();
        return Expect.Failure(() => f.Disable(), "MFA_REAUTHENTICATION_REQUIRED");
    }

    [Fact, UnitCase("FN-004-02", "UTCID01", "N", Pre = "ACTIVE authenticator; recent MFA; reset started", Input = "confirm the new authenticator with 654321",
        Return = "New authenticator ACTIVE; old one REVOKED", Log = "MfaResetCompleted")]
    public async Task FN004_02_UTCID01_ResetReplacesAuthenticator()
    {
        var f = new MfaFlow(recentMfa: true);
        var old = f.ActiveFactor();

        var setup = await f.Setup(reset: true);
        await f.Confirm(setup.FactorId, "654321", reset: true);

        Assert.Equal(MfaFactorStatus.REVOKED, old.Status);
        Assert.Equal(MfaFactorStatus.ACTIVE, f.H.Mfa.Factors.Single(x => x.FactorId == setup.FactorId).Status);
    }

    // FN-004-03 Regenerate recovery codes
    [Fact, UnitCase("FN-004-03", "UTCID01", "N", Pre = "ACTIVE authenticator with old codes; recent MFA", Input = "password", Return = "8 new codes; old codes expired",
        Log = "MfaRecoveryCodesRegenerated")]
    public async Task FN004_03_UTCID01_RegenerateReplacesCodes()
    {
        var f = new MfaFlow(recentMfa: true);
        f.RecoveryCode(f.ActiveFactor(), "OLD-0001");

        var result = await f.Regenerate();

        Assert.Equal(8, result.RecoveryCodes.Count);
        Assert.Equal(FixedClock.T0, f.H.Mfa.Codes[0].ExpiresAt);
    }

    [Fact, UnitCase("FN-004-02", "UTCID02", "A", Pre = "Reset started (new PENDING authenticator); old one ACTIVE", Input = "confirm reset with wrong code 000000", Return = "Old authenticator stays ACTIVE",
        Exception = "IamException MFA_INVALID_CODE")]
    public async Task FN004_02_UTCID02_WrongCodeKeepsOldAuthenticator()
    {
        var f = new MfaFlow(recentMfa: true);
        var old = f.ActiveFactor();
        var setup = await f.Setup(reset: true);

        await Expect.Failure(() => f.Confirm(setup.FactorId, "000000", reset: true), "MFA_INVALID_CODE");
        Assert.Equal(MfaFactorStatus.ACTIVE, old.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID04", "B", Pre = "ACTIVE authenticator; sign-in at the MFA step", Input = "blank recovery code", Return = "No tokens", Exception = "IamException MFA_RECOVERY_CODE_INVALID")]
    public Task FN004_02_UTCID04_BlankRecoveryCodeIsRefused()
    {
        var f = new MfaFlow();
        f.ActiveFactor();
        f.ChallengeIssued();
        return Expect.Failure(() => f.VerifyRecovery("   "), "MFA_RECOVERY_CODE_INVALID");
    }

}
