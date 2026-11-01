using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>FN-004 MFA setup, reset/disable and recovery codes. TOTP code "123456" is valid at T0 (see FakeTotp).</summary>
public sealed partial class MfaTests
{
    private readonly IamHarness _h = new();

    private (Account Account, Session Session) SignedIn(bool recentMfa = false)
    {
        var account = _h.Accounts.Seed();
        return (account, _h.Auth.OpenSession(account.AccountId, FixedClock.T0, recentMfa));
    }

    // FN-004-01 Set up and confirm MFA
    [Fact, UnitCase("FN-004-01", "UTCID01", "N", Pre = "Signed-in account without MFA", Input = "currentPassword=Password1!",
        Return = "PENDING TOTP factor; otpauth URI and manual key returned")]
    public async Task FN004_01_UTCID01_Setup_WithPassword_CreatesPendingFactor()
    {
        var (account, session) = SignedIn();
        var setup = await _h.MfaService().SetupAsync(account.AccountId, session.SessionId, "Password1!");
        Assert.StartsWith("otpauth://totp/", setup.OtpauthUri);
        Assert.Equal(MfaFactorStatus.PENDING, Assert.Single(_h.Mfa.Factors).Status);
    }

    [Fact, UnitCase("FN-004-01", "UTCID02", "N", Pre = "PENDING factor created at T0", Input = "factorId; code=123456",
        Return = "Factor ACTIVE; 8 recovery codes; RequiresReauthentication=true", Log = "MfaEnabled")]
    public async Task FN004_01_UTCID02_Confirm_ValidCode_ActivatesFactor()
    {
        var (account, session) = SignedIn();
        var service = _h.MfaService();
        var setup = await service.SetupAsync(account.AccountId, session.SessionId, "Password1!");
        var result = await service.ConfirmAsync(account.AccountId, session.SessionId, setup.FactorId, "123456");
        Assert.Equal(8, result.RecoveryCodes.Count);
        Assert.True(result.RequiresReauthentication);
        Assert.Equal(MfaFactorStatus.ACTIVE, _h.Mfa.Factors.Single().Status);
        Assert.Contains("MfaEnabled", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-004-01", "UTCID03", "A", Pre = "PENDING factor", Input = "code=000000 (wrong)",
        Return = "Factor stays PENDING; LastMfaFailureAt=T0", Exception = "IamException MFA_INVALID_CODE")]
    public async Task FN004_01_UTCID03_Confirm_WrongCode_RecordsFailure()
    {
        var (account, session) = SignedIn();
        var service = _h.MfaService();
        var setup = await service.SetupAsync(account.AccountId, session.SessionId, "Password1!");
        var ex = await Assert.ThrowsAsync<IamException>(() => service.ConfirmAsync(account.AccountId, session.SessionId, setup.FactorId, "000000"));
        Assert.Equal("MFA_INVALID_CODE", ex.Code);
        Assert.Equal(FixedClock.T0, _h.Accounts.States[account.AccountId].LastMfaFailureAt);
        Assert.Equal(MfaFactorStatus.PENDING, _h.Mfa.Factors.Single().Status);
    }

    [Fact, UnitCase("FN-004-01", "UTCID04", "B", Pre = "PENDING factor created 15 minutes ago (setup lifetime 15 min)", Input = "code=123456",
        Return = "Factor not activated", Exception = "IamException MFA_SETUP_NOT_FOUND")]
    public async Task FN004_01_UTCID04_Confirm_AfterSetupLifetime_NotFound()
    {
        var (account, session) = SignedIn();
        var service = _h.MfaService();
        var setup = await service.SetupAsync(account.AccountId, session.SessionId, "Password1!");
        _h.Clock.Now = FixedClock.T0.AddMinutes(15);
        session.IdleExpiresAt = _h.Clock.Now.AddMinutes(30);
        var ex = await Assert.ThrowsAsync<IamException>(() => service.ConfirmAsync(account.AccountId, session.SessionId, setup.FactorId, "123456"));
        Assert.Equal("MFA_SETUP_NOT_FOUND", ex.Code);
    }

    [Fact, UnitCase("FN-004-01", "UTCID05", "A", Pre = "Account already has an ACTIVE factor", Input = "setup with correct password",
        Return = "No new factor", Exception = "IamException MFA_ALREADY_ENABLED")]
    public async Task FN004_01_UTCID05_Setup_AlreadyEnabled_Conflict()
    {
        var (account, session) = SignedIn();
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.MfaService().SetupAsync(account.AccountId, session.SessionId, "Password1!"));
        Assert.Equal("MFA_ALREADY_ENABLED", ex.Code);
    }

    [Fact, UnitCase("FN-004-01", "UTCID06", "N", Pre = "ACTIVE factor; login returned MFA_VERIFY challenge", Input = "challenge token; code=123456",
        Return = "TokenPair; session MFA verified", Log = "AccountLoggedIn")]
    public async Task FN004_01_UTCID06_VerifyLogin_ValidCode_IssuesTokens()
    {
        var (account, session) = SignedIn();
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        _h.Challenges.Identity = new MfaChallengeIdentity(account.AccountId, session.SessionId, _h.Accounts.States[account.AccountId].SecurityStamp, "MFA_VERIFY");
        var pair = await _h.MfaService().VerifyLoginAsync("challenge:MFA_VERIFY", "123456");
        Assert.EndsWith("-otp", pair.AccessToken);
        Assert.Equal(FixedClock.T0, session.MfaVerifiedAt);
    }

    [Fact, UnitCase("FN-004-01", "UTCID07", "A", Pre = "ACTIVE factor; code 123456 already accepted at T0", Input = "same code 123456 again",
        Return = "No token", Exception = "IamException MFA_CODE_REPLAYED")]
    public async Task FN004_01_UTCID07_Reverify_ReplayedCode_Rejected()
    {
        var (account, session) = SignedIn();
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        var service = _h.MfaService();
        await service.ReverifyAsync(account.AccountId, session.SessionId, "123456");
        var ex = await Assert.ThrowsAsync<IamException>(() => service.ReverifyAsync(account.AccountId, session.SessionId, "123456"));
        Assert.Equal("MFA_CODE_REPLAYED", ex.Code);
    }

    // FN-004-02 Recover/reset or disable MFA
    [Fact, UnitCase("FN-004-02", "UTCID01", "N", Pre = "ACTIVE factor, MFA verified 1 minute ago, not required by policy", Input = "disable; password=Password1!",
        Return = "Factor REVOKED; sessions revoked; stamp rotated", Log = "MfaDisabled")]
    public async Task FN004_02_UTCID01_Disable_RecentMfa_RevokesFactor()
    {
        var (account, session) = SignedIn(recentMfa: true);
        var factor = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        await _h.MfaService().DisableAsync(account.AccountId, session.SessionId, "Password1!");
        Assert.Equal(MfaFactorStatus.REVOKED, factor.Status);
        Assert.Contains(account.AccountId, _h.Accounts.SessionRevocations);
        Assert.Contains("MfaDisabled", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-004-02", "UTCID02", "A", Pre = "ACTIVE factor; MFA required by policy (admin role)", Input = "disable; password=Password1!",
        Return = "Factor stays ACTIVE", Exception = "IamException MFA_REQUIRED_BY_POLICY")]
    public async Task FN004_02_UTCID02_Disable_RequiredByPolicy_Forbidden()
    {
        var (account, session) = SignedIn(recentMfa: true);
        var factor = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        _h.Requirement.Decision = new MfaDecision(MfaRequirement.None, true);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.MfaService().DisableAsync(account.AccountId, session.SessionId, "Password1!"));
        Assert.Equal("MFA_REQUIRED_BY_POLICY", ex.Code);
        Assert.Equal(MfaFactorStatus.ACTIVE, factor.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID03", "B", Pre = "ACTIVE factor; last MFA verification 11 minutes ago (recent window 10 min)", Input = "disable; password=Password1!",
        Return = "Factor stays ACTIVE", Exception = "IamException MFA_REAUTHENTICATION_REQUIRED")]
    public async Task FN004_02_UTCID03_Disable_StaleMfa_RequiresReauthentication()
    {
        var (account, session) = SignedIn();
        session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-11);
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.MfaService().DisableAsync(account.AccountId, session.SessionId, "Password1!"));
        Assert.Equal("MFA_REAUTHENTICATION_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-004-02", "UTCID04", "N", Pre = "ACTIVE factor with unused recovery code RC-0001; MFA_VERIFY challenge", Input = "useRecovery=true; code=RC-0001",
        Return = "TokenPair; recovery code marked used", Log = "MfaRecoveryCodeUsed")]
    public async Task FN004_02_UTCID04_VerifyLogin_RecoveryCode_Accepted()
    {
        var (account, session) = SignedIn();
        var factor = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        _h.Mfa.Add(new MfaRecoveryCode { RecoveryCodeId = Guid.NewGuid(), FactorId = factor.FactorId, CodeHash = System.Text.Encoding.UTF8.GetBytes("rc:RC-0001"), CreatedAt = FixedClock.T0 });
        _h.Challenges.Identity = new MfaChallengeIdentity(account.AccountId, session.SessionId, _h.Accounts.States[account.AccountId].SecurityStamp, "MFA_VERIFY");
        await _h.MfaService().VerifyLoginAsync("challenge:MFA_VERIFY", "RC-0001", useRecovery: true);
        Assert.NotNull(_h.Mfa.Codes.Single().UsedAt);
        Assert.Contains("MfaRecoveryCodeUsed", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-004-02", "UTCID05", "A", Pre = "Recovery code RC-0001 already used", Input = "useRecovery=true; code=RC-0001",
        Return = "No token", Exception = "IamException MFA_RECOVERY_CODE_INVALID")]
    public async Task FN004_02_UTCID05_VerifyLogin_UsedRecoveryCode_Rejected()
    {
        var (account, session) = SignedIn();
        var factor = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        _h.Mfa.Add(new MfaRecoveryCode { RecoveryCodeId = Guid.NewGuid(), FactorId = factor.FactorId, CodeHash = System.Text.Encoding.UTF8.GetBytes("rc:RC-0001"),
            CreatedAt = FixedClock.T0, UsedAt = FixedClock.T0.AddDays(-1) });
        _h.Challenges.Identity = new MfaChallengeIdentity(account.AccountId, session.SessionId, _h.Accounts.States[account.AccountId].SecurityStamp, "MFA_VERIFY");
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.MfaService().VerifyLoginAsync("challenge:MFA_VERIFY", "RC-0001", useRecovery: true));
        Assert.Equal("MFA_RECOVERY_CODE_INVALID", ex.Code);
    }

    [Fact, UnitCase("FN-004-02", "UTCID06", "N", Pre = "ACTIVE factor, recent MFA; reset started (new PENDING factor)", Input = "reset confirm; code=123456",
        Return = "New factor ACTIVE, old factor REVOKED", Log = "MfaResetCompleted")]
    public async Task FN004_02_UTCID06_Reset_ReplacesFactor()
    {
        var (account, session) = SignedIn(recentMfa: true);
        var old = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        var service = _h.MfaService();
        var setup = await service.SetupAsync(account.AccountId, session.SessionId, "Password1!", reset: true);
        await service.ConfirmAsync(account.AccountId, session.SessionId, setup.FactorId, "654321", reset: true);
        Assert.Equal(MfaFactorStatus.REVOKED, old.Status);
        Assert.Equal(MfaFactorStatus.ACTIVE, _h.Mfa.Factors.Single(f => f.FactorId == setup.FactorId).Status);
        Assert.Contains("MfaResetCompleted", _h.Accounts.EventTypes);
    }

    // FN-004-03 Regenerate recovery codes
    [Fact, UnitCase("FN-004-03", "UTCID01", "N", Pre = "ACTIVE factor with 8 old codes, recent MFA", Input = "password=Password1!",
        Return = "8 new codes; old codes expired", Log = "MfaRecoveryCodesRegenerated")]
    public async Task FN004_03_UTCID01_Regenerate_ExpiresOldCodes()
    {
        var (account, session) = SignedIn(recentMfa: true);
        var factor = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        _h.Mfa.Add(new MfaRecoveryCode { RecoveryCodeId = Guid.NewGuid(), FactorId = factor.FactorId, CodeHash = [9], CreatedAt = FixedClock.T0.AddDays(-1) });
        var result = await _h.MfaService().RegenerateAsync(account.AccountId, session.SessionId, "Password1!");
        Assert.Equal(8, result.RecoveryCodes.Count);
        Assert.Equal(FixedClock.T0, _h.Mfa.Codes[0].ExpiresAt);
        Assert.Contains("MfaRecoveryCodesRegenerated", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-004-03", "UTCID02", "A", Pre = "ACTIVE factor, recent MFA", Input = "password=Wrong1!x",
        Return = "Old codes kept", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public async Task FN004_03_UTCID02_Regenerate_WrongPassword_Rejected()
    {
        var (account, session) = SignedIn(recentMfa: true);
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.MfaService().RegenerateAsync(account.AccountId, session.SessionId, "Wrong1!x"));
        Assert.Equal("CURRENT_PASSWORD_INVALID", ex.Code);
    }

    [Fact, UnitCase("FN-004-03", "UTCID03", "A", Pre = "Account without MFA", Input = "password=Password1!",
        Return = "No codes", Exception = "IamException MFA_NOT_ENABLED")]
    public async Task FN004_03_UTCID03_Regenerate_WithoutMfa_Rejected()
    {
        var (account, session) = SignedIn(recentMfa: true);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.MfaService().RegenerateAsync(account.AccountId, session.SessionId, "Password1!"));
        Assert.Equal("MFA_NOT_ENABLED", ex.Code);
    }

    [Fact, UnitCase("FN-004-03", "UTCID04", "B", Pre = "ACTIVE factor; MFA verified exactly 10 minutes ago (window 10 min)", Input = "password=Password1!",
        Return = "New codes issued (boundary inside window)", Log = "MfaRecoveryCodesRegenerated")]
    public async Task FN004_03_UTCID04_Regenerate_AtRecentWindowEdge_Allowed()
    {
        var (account, session) = SignedIn();
        session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-10);
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        var result = await _h.MfaService().RegenerateAsync(account.AccountId, session.SessionId, "Password1!");
        Assert.Equal(8, result.RecoveryCodes.Count);
    }
}
