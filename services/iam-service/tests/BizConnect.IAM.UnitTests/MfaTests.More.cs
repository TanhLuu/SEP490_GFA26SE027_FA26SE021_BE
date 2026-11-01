using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>Additional FN-004 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class MfaTests
{
    private static async Task<string> Code(Func<Task> action) => (await Assert.ThrowsAsync<IamException>(action)).Code;
    private void Challenge(Account account, Session session, string purpose = "MFA_VERIFY")
        => _h.Challenges.Identity = new MfaChallengeIdentity(account.AccountId, session.SessionId, _h.Accounts.States[account.AccountId].SecurityStamp, purpose);

    // FN-004-01
    [Fact, UnitCase("FN-004-01", "UTCID08", "A", Pre = "Signed-in account without MFA", Input = "currentPassword=Wrong1!x",
        Return = "No factor", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public async Task FN004_01_UTCID08_Setup_WrongPassword_Rejected()
    {
        var (account, session) = SignedIn();
        Assert.Equal("CURRENT_PASSWORD_INVALID", await Code(() => _h.MfaService().SetupAsync(account.AccountId, session.SessionId, "Wrong1!x")));
        Assert.Empty(_h.Mfa.Factors);
    }

    [Fact, UnitCase("FN-004-01", "UTCID09", "B", Pre = "Signed-in account without MFA", Input = "currentPassword of 129 characters",
        Return = "No factor", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public async Task FN004_01_UTCID09_Setup_PasswordTooLong_Rejected()
    {
        var (account, session) = SignedIn();
        Assert.Equal("CURRENT_PASSWORD_INVALID", await Code(() => _h.MfaService().SetupAsync(account.AccountId, session.SessionId, new string('P', 129))));
    }

    [Fact, UnitCase("FN-004-01", "UTCID10", "A", Pre = "Current session was revoked", Input = "setup with correct password",
        Return = "No factor", Exception = "IamException UNAUTHORIZED")]
    public async Task FN004_01_UTCID10_Setup_RevokedSession_Unauthorized()
    {
        var (account, session) = SignedIn();
        session.RevokedAt = FixedClock.T0.AddMinutes(-1);
        Assert.Equal("UNAUTHORIZED", await Code(() => _h.MfaService().SetupAsync(account.AccountId, session.SessionId, "Password1!")));
    }

    [Fact, UnitCase("FN-004-01", "UTCID11", "B", Pre = "Session idle expiry exactly T0", Input = "setup at T0",
        Return = "No factor", Exception = "IamException UNAUTHORIZED")]
    public async Task FN004_01_UTCID11_Setup_IdleExpiredNow_Unauthorized()
    {
        var (account, session) = SignedIn();
        session.IdleExpiresAt = FixedClock.T0;
        Assert.Equal("UNAUTHORIZED", await Code(() => _h.MfaService().SetupAsync(account.AccountId, session.SessionId, "Password1!")));
    }

    [Fact, UnitCase("FN-004-01", "UTCID12", "N", Pre = "PENDING factor F1 from an earlier setup", Input = "setup again",
        Return = "F1 REVOKED; new PENDING factor F2")]
    public async Task FN004_01_UTCID12_Setup_Again_RevokesPrevious()
    {
        var (account, session) = SignedIn();
        var service = _h.MfaService();
        var first = await service.SetupAsync(account.AccountId, session.SessionId, "Password1!");
        var second = await service.SetupAsync(account.AccountId, session.SessionId, "Password1!");
        Assert.Equal(MfaFactorStatus.REVOKED, _h.Mfa.Factors.Single(f => f.FactorId == first.FactorId).Status);
        Assert.Equal(MfaFactorStatus.PENDING, _h.Mfa.Factors.Single(f => f.FactorId == second.FactorId).Status);
    }

    [Fact, UnitCase("FN-004-01", "UTCID13", "A", Pre = "No PENDING factor with this id", Input = "confirm random factorId; code=123456",
        Return = "Nothing activated", Exception = "IamException MFA_SETUP_NOT_FOUND")]
    public async Task FN004_01_UTCID13_Confirm_UnknownFactor_NotFound()
    {
        var (account, session) = SignedIn();
        Assert.Equal("MFA_SETUP_NOT_FOUND", await Code(() => _h.MfaService().ConfirmAsync(account.AccountId, session.SessionId, Guid.NewGuid(), "123456")));
    }

    [Fact, UnitCase("FN-004-01", "UTCID14", "B", Pre = "PENDING factor", Input = "code=654321 (next 30-second window)",
        Return = "Factor ACTIVE (allowed clock drift)", Log = "MfaEnabled")]
    public async Task FN004_01_UTCID14_Confirm_NextWindowCode_Accepted()
    {
        var (account, session) = SignedIn();
        var service = _h.MfaService();
        var setup = await service.SetupAsync(account.AccountId, session.SessionId, "Password1!");
        await service.ConfirmAsync(account.AccountId, session.SessionId, setup.FactorId, "654321");
        Assert.Equal(MfaFactorStatus.ACTIVE, _h.Mfa.Factors.Single().Status);
    }

    [Fact, UnitCase("FN-004-01", "UTCID15", "A", Pre = "ACTIVE factor; MFA_VERIFY challenge", Input = "code=000000",
        Return = "No token; failure recorded", Exception = "IamException MFA_INVALID_CODE")]
    public async Task FN004_01_UTCID15_VerifyLogin_WrongCode_Rejected()
    {
        var (account, session) = SignedIn();
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        Challenge(account, session);
        Assert.Equal("MFA_INVALID_CODE", await Code(() => _h.MfaService().VerifyLoginAsync("challenge:MFA_VERIFY", "000000")));
        Assert.Equal(FixedClock.T0, _h.Accounts.States[account.AccountId].LastMfaFailureAt);
    }

    // FN-004-02
    [Fact, UnitCase("FN-004-02", "UTCID07", "A", Pre = "ACTIVE factor, recent MFA", Input = "disable; password=Wrong1!x",
        Return = "Factor stays ACTIVE", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public async Task FN004_02_UTCID07_Disable_WrongPassword_Rejected()
    {
        var (account, session) = SignedIn(recentMfa: true);
        var factor = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        Assert.Equal("CURRENT_PASSWORD_INVALID", await Code(() => _h.MfaService().DisableAsync(account.AccountId, session.SessionId, "Wrong1!x")));
        Assert.Equal(MfaFactorStatus.ACTIVE, factor.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID08", "A", Pre = "Account without MFA", Input = "disable; password=Password1!",
        Return = "No change", Exception = "IamException MFA_NOT_ENABLED")]
    public async Task FN004_02_UTCID08_Disable_WithoutMfa_Rejected()
    {
        var (account, session) = SignedIn(recentMfa: true);
        Assert.Equal("MFA_NOT_ENABLED", await Code(() => _h.MfaService().DisableAsync(account.AccountId, session.SessionId, "Password1!")));
    }

    [Fact, UnitCase("FN-004-02", "UTCID09", "B", Pre = "ACTIVE factor; MFA verified exactly 10 minutes ago", Input = "disable; password=Password1!",
        Return = "Factor REVOKED (inside recent window)", Log = "MfaDisabled")]
    public async Task FN004_02_UTCID09_Disable_AtRecentWindowEdge_Allowed()
    {
        var (account, session) = SignedIn();
        session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-10);
        var factor = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        await _h.MfaService().DisableAsync(account.AccountId, session.SessionId, "Password1!");
        Assert.Equal(MfaFactorStatus.REVOKED, factor.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID10", "A", Pre = "Account without MFA, recent session", Input = "start reset (setup reset=true)",
        Return = "No factor", Exception = "IamException MFA_NOT_ENABLED")]
    public async Task FN004_02_UTCID10_ResetSetup_WithoutMfa_Rejected()
    {
        var (account, session) = SignedIn(recentMfa: true);
        Assert.Equal("MFA_NOT_ENABLED", await Code(() => _h.MfaService().SetupAsync(account.AccountId, session.SessionId, "Password1!", reset: true)));
    }

    [Fact, UnitCase("FN-004-02", "UTCID11", "A", Pre = "ACTIVE factor; no MFA verification in this session", Input = "start reset",
        Return = "No factor", Exception = "IamException MFA_REAUTHENTICATION_REQUIRED")]
    public async Task FN004_02_UTCID11_ResetSetup_NoRecentMfa_Rejected()
    {
        var (account, session) = SignedIn();
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        Assert.Equal("MFA_REAUTHENTICATION_REQUIRED", await Code(() => _h.MfaService().SetupAsync(account.AccountId, session.SessionId, "Password1!", reset: true)));
    }

    [Fact, UnitCase("FN-004-02", "UTCID12", "A", Pre = "Reset started (PENDING factor), old factor ACTIVE", Input = "reset confirm; code=000000",
        Return = "Old factor stays ACTIVE", Exception = "IamException MFA_INVALID_CODE")]
    public async Task FN004_02_UTCID12_ResetConfirm_WrongCode_KeepsOldFactor()
    {
        var (account, session) = SignedIn(recentMfa: true);
        var old = _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        var service = _h.MfaService();
        var setup = await service.SetupAsync(account.AccountId, session.SessionId, "Password1!", reset: true);
        Assert.Equal("MFA_INVALID_CODE", await Code(() => service.ConfirmAsync(account.AccountId, session.SessionId, setup.FactorId, "000000", reset: true)));
        Assert.Equal(MfaFactorStatus.ACTIVE, old.Status);
    }

    [Fact, UnitCase("FN-004-02", "UTCID13", "B", Pre = "ACTIVE factor; MFA_VERIFY challenge", Input = "useRecovery=true; code='   ' (blank)",
        Return = "No token", Exception = "IamException MFA_RECOVERY_CODE_INVALID")]
    public async Task FN004_02_UTCID13_VerifyLogin_BlankRecoveryCode_Rejected()
    {
        var (account, session) = SignedIn();
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        Challenge(account, session);
        Assert.Equal("MFA_RECOVERY_CODE_INVALID", await Code(() => _h.MfaService().VerifyLoginAsync("challenge:MFA_VERIFY", "   ", useRecovery: true)));
    }

    [Fact, UnitCase("FN-004-02", "UTCID14", "A", Pre = "Security stamp rotated after the challenge was issued", Input = "challenge token; code=123456",
        Return = "No token", Exception = "IamException MFA_CHALLENGE_INVALID")]
    public async Task FN004_02_UTCID14_VerifyLogin_StaleStamp_Rejected()
    {
        var (account, session) = SignedIn();
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        Challenge(account, session);
        _h.Accounts.States[account.AccountId].SecurityStamp = Guid.NewGuid();
        Assert.Equal("MFA_CHALLENGE_INVALID", await Code(() => _h.MfaService().VerifyLoginAsync("challenge:MFA_VERIFY", "123456")));
    }

    [Fact, UnitCase("FN-004-02", "UTCID15", "A", Pre = "Session already MFA verified", Input = "same challenge token used again",
        Return = "No second token pair", Exception = "IamException MFA_CHALLENGE_INVALID")]
    public async Task FN004_02_UTCID15_VerifyLogin_AlreadyVerifiedSession_Rejected()
    {
        var (account, session) = SignedIn(recentMfa: true);
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        Challenge(account, session);
        Assert.Equal("MFA_CHALLENGE_INVALID", await Code(() => _h.MfaService().VerifyLoginAsync("challenge:MFA_VERIFY", "123456")));
    }

    [Fact, UnitCase("FN-004-02", "UTCID16", "A", Pre = "Recovery code RC-0001 belongs to a revoked older factor", Input = "useRecovery=true; code=RC-0001",
        Return = "No token", Exception = "IamException MFA_RECOVERY_CODE_INVALID")]
    public async Task FN004_02_UTCID16_VerifyLogin_CodeOfOtherFactor_Rejected()
    {
        var (account, session) = SignedIn();
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        _h.Mfa.Add(new MfaRecoveryCode { RecoveryCodeId = Guid.NewGuid(), FactorId = Guid.NewGuid(), CodeHash = System.Text.Encoding.UTF8.GetBytes("rc:RC-0001"), CreatedAt = FixedClock.T0 });
        Challenge(account, session);
        Assert.Equal("MFA_RECOVERY_CODE_INVALID", await Code(() => _h.MfaService().VerifyLoginAsync("challenge:MFA_VERIFY", "RC-0001", useRecovery: true)));
    }

    // FN-004-03
    [Fact, UnitCase("FN-004-03", "UTCID05", "B", Pre = "ACTIVE factor; MFA verified 10 minutes 1 second ago", Input = "password=Password1!",
        Return = "No codes", Exception = "IamException MFA_REAUTHENTICATION_REQUIRED")]
    public async Task FN004_03_UTCID05_Regenerate_JustOutsideWindow_Rejected()
    {
        var (account, session) = SignedIn();
        session.MfaVerifiedAt = FixedClock.T0.AddMinutes(-10).AddSeconds(-1);
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        Assert.Equal("MFA_REAUTHENTICATION_REQUIRED", await Code(() => _h.MfaService().RegenerateAsync(account.AccountId, session.SessionId, "Password1!")));
    }

    [Fact, UnitCase("FN-004-03", "UTCID06", "A", Pre = "Session on device D1 which was revoked", Input = "password=Password1!",
        Return = "No codes", Exception = "IamException UNAUTHORIZED")]
    public async Task FN004_03_UTCID06_Regenerate_RevokedDevice_Unauthorized()
    {
        var account = _h.Accounts.Seed();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId, DeviceIdentifierHash = [1], FirstSeenAt = FixedClock.T0, RevokedAt = FixedClock.T0 };
        _h.Auth.Add(device);
        var session = _h.Auth.OpenSession(account.AccountId, FixedClock.T0, mfaVerified: true, deviceId: device.DeviceId);
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        Assert.Equal("UNAUTHORIZED", await Code(() => _h.MfaService().RegenerateAsync(account.AccountId, session.SessionId, "Password1!")));
    }

    [Fact, UnitCase("FN-004-03", "UTCID07", "N", Pre = "ACTIVE factor, recent MFA", Input = "regenerate twice",
        Return = "Only the 8 codes of the second run remain usable")]
    public async Task FN004_03_UTCID07_RegenerateTwice_OnlyLatestUsable()
    {
        var (account, session) = SignedIn(recentMfa: true);
        _h.Mfa.SeedActive(account.AccountId, FixedClock.T0);
        var service = _h.MfaService();
        await service.RegenerateAsync(account.AccountId, session.SessionId, "Password1!");
        await service.RegenerateAsync(account.AccountId, session.SessionId, "Password1!");
        Assert.Equal(8, _h.Mfa.Codes.Count(c => c.ExpiresAt == null && c.UsedAt == null));
        Assert.Equal(16, _h.Mfa.Codes.Count);
    }
}
