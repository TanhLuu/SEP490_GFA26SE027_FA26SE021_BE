using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Mfa.Commands;

public sealed class RecoverAndDisableMfaTests
{
    // FN-004-02 Recover/reset or disable MFA
    [Fact, UnitCase("FN-004-02", "UTCID01", "N", Pre = "ACTIVE authenticator; MFA verified 1 minute ago; not required by policy", Input = "disable with password",
        Return = "Authenticator REVOKED; all sessions revoked", Log = "MfaDisabled")]
    public async Task FN004_02_UTCID01_DisableRevokesFactor()
    {
        var f = new MfaFlow(recentMfa: true);
        var factor = f.ActiveFactor();

        await f.Disable();

        Assert.Equal(MfaFactorStatus.REVOKED, factor.Status);
        Assert.Contains(f.Id, f.H.Accounts.SessionRevocations);
    }

    [Fact, UnitCase("FN-004-02", "UTCID02", "A", Pre = "ACTIVE authenticator; MFA required by policy (admin role)", Input = "disable with password", Return = "Stays ACTIVE",
        Exception = "IamException MFA_REQUIRED_BY_POLICY")]
    public async Task FN004_02_UTCID02_RequiredMfaCannotBeDisabled()
    {
        var f = new MfaFlow(recentMfa: true);
        var factor = f.ActiveFactor();
        f.H.Requirement.Decision = new MfaDecision(MfaRequirement.None, true);

        await Expect.Failure(() => f.Disable(), "MFA_REQUIRED_BY_POLICY");
        Assert.Equal(MfaFactorStatus.ACTIVE, factor.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID03", "B", Pre = "Last MFA check 11 minutes ago (window 10 min)", Input = "disable with password", Return = "Stays ACTIVE",
        Exception = "IamException MFA_REAUTHENTICATION_REQUIRED")]
    public Task FN004_02_UTCID03_StaleMfaMustBeRechecked()
    {
        var f = new MfaFlow();
        f.Session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-11);
        f.ActiveFactor();
        return Expect.Failure(() => f.Disable(), "MFA_REAUTHENTICATION_REQUIRED");
    }

    [Fact, UnitCase("FN-004-02", "UTCID04", "N", Pre = "Unused recovery code RC-0001; sign-in at the MFA step", Input = "recovery code RC-0001", Return = "Tokens issued; code marked used",
        Log = "MfaRecoveryCodeUsed")]
    public async Task FN004_02_UTCID04_RecoveryCodeSignsIn()
    {
        var f = new MfaFlow();
        f.RecoveryCode(f.ActiveFactor(), "RC-0001");
        f.ChallengeIssued();

        await f.VerifyRecovery("RC-0001");

        Assert.NotNull(f.H.Mfa.Codes.Single().UsedAt);
    }

    [Fact, UnitCase("FN-004-02", "UTCID05", "A", Pre = "Recovery code RC-0001 already used", Input = "recovery code RC-0001", Return = "Refused", Exception = "IamException MFA_RECOVERY_CODE_INVALID")]
    public Task FN004_02_UTCID05_UsedRecoveryCodeIsRefused()
    {
        var f = new MfaFlow();
        f.RecoveryCode(f.ActiveFactor(), "RC-0001", usedAt: FixedClock.T0.AddDays(-1));
        f.ChallengeIssued();
        return Expect.Failure(() => f.VerifyRecovery("RC-0001"), "MFA_RECOVERY_CODE_INVALID");
    }

    [Fact, UnitCase("FN-004-02", "UTCID06", "N", Pre = "ACTIVE authenticator; recent MFA; reset started", Input = "confirm the new authenticator with 654321",
        Return = "New authenticator ACTIVE; old one REVOKED", Log = "MfaResetCompleted")]
    public async Task FN004_02_UTCID06_ResetReplacesAuthenticator()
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

    [Fact, UnitCase("FN-004-03", "UTCID02", "A", Pre = "ACTIVE authenticator; recent MFA", Input = "wrong password", Return = "Old codes kept", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public Task FN004_03_UTCID02_PasswordIsRequired()
    {
        var f = new MfaFlow(recentMfa: true);
        f.ActiveFactor();
        return Expect.Failure(() => f.Regenerate("Wrong1!x"), "CURRENT_PASSWORD_INVALID");
    }

    [Fact, UnitCase("FN-004-03", "UTCID03", "A", Pre = "Account without MFA", Input = "password", Return = "No codes", Exception = "IamException MFA_NOT_ENABLED")]
    public Task FN004_03_UTCID03_NeedsMfa() => Expect.Failure(() => new MfaFlow(recentMfa: true).Regenerate(), "MFA_NOT_ENABLED");

    [Fact, UnitCase("FN-004-03", "UTCID04", "B", Pre = "MFA verified exactly 10 minutes ago (window 10 min)", Input = "password", Return = "New codes issued")]
    public async Task FN004_03_UTCID04_WindowEdgeIsStillRecent()
    {
        var f = new MfaFlow();
        f.Session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-10);
        f.ActiveFactor();

        Assert.Equal(8, (await f.Regenerate()).RecoveryCodes.Count);
    }

    [Fact, UnitCase("FN-004-02", "UTCID07", "A", Pre = "ACTIVE authenticator; recent MFA", Input = "disable with a wrong password", Return = "Stays ACTIVE", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public async Task FN004_02_UTCID07_DisableNeedsPassword()
    {
        var f = new MfaFlow(recentMfa: true);
        var factor = f.ActiveFactor();

        await Expect.Failure(() => f.Disable("Wrong1!x"), "CURRENT_PASSWORD_INVALID");
        Assert.Equal(MfaFactorStatus.ACTIVE, factor.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID08", "A", Pre = "Account without MFA", Input = "disable with password", Return = "Nothing changes", Exception = "IamException MFA_NOT_ENABLED")]
    public Task FN004_02_UTCID08_NothingToDisable() => Expect.Failure(() => new MfaFlow(recentMfa: true).Disable(), "MFA_NOT_ENABLED");

    [Fact, UnitCase("FN-004-02", "UTCID09", "B", Pre = "MFA verified exactly 10 minutes ago (window 10 min)", Input = "disable with password", Return = "Authenticator REVOKED (still recent)")]
    public async Task FN004_02_UTCID09_WindowEdgeStillAllowsDisable()
    {
        var f = new MfaFlow();
        f.Session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-10);
        var factor = f.ActiveFactor();

        await f.Disable();

        Assert.Equal(MfaFactorStatus.REVOKED, factor.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID10", "A", Pre = "Reset started (new PENDING authenticator); old one ACTIVE", Input = "confirm reset with wrong code 000000", Return = "Old authenticator stays ACTIVE",
        Exception = "IamException MFA_INVALID_CODE")]
    public async Task FN004_02_UTCID10_WrongCodeKeepsOldAuthenticator()
    {
        var f = new MfaFlow(recentMfa: true);
        var old = f.ActiveFactor();
        var setup = await f.Setup(reset: true);

        await Expect.Failure(() => f.Confirm(setup.FactorId, "000000", reset: true), "MFA_INVALID_CODE");
        Assert.Equal(MfaFactorStatus.ACTIVE, old.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID11", "B", Pre = "ACTIVE authenticator; sign-in at the MFA step", Input = "blank recovery code", Return = "No tokens", Exception = "IamException MFA_RECOVERY_CODE_INVALID")]
    public Task FN004_02_UTCID11_BlankRecoveryCodeIsRefused()
    {
        var f = new MfaFlow();
        f.ActiveFactor();
        f.ChallengeIssued();
        return Expect.Failure(() => f.VerifyRecovery("   "), "MFA_RECOVERY_CODE_INVALID");
    }

    [Fact, UnitCase("FN-004-03", "UTCID05", "B", Pre = "MFA verified 10 minutes 1 second ago (window 10 min)", Input = "regenerate with password", Return = "No new codes",
        Exception = "IamException MFA_REAUTHENTICATION_REQUIRED")]
    public Task FN004_03_UTCID05_JustOutsideWindowNeedsRecheck()
    {
        var f = new MfaFlow();
        f.Session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-10).AddSeconds(-1);
        f.ActiveFactor();
        return Expect.Failure(() => f.Regenerate(), "MFA_REAUTHENTICATION_REQUIRED");
    }
}
