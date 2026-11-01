using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>Additional FN-001/FN-003 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class AccountTests
{
    [Fact, UnitCase("FN-001-01", "UTCID06", "A", Pre = "Email not registered yet", Input = "email='abc' (no domain)",
        Return = "No account created", Exception = "IamException INVALID_EMAIL")]
    public async Task FN001_01_UTCID06_Register_MalformedEmail_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().RegisterAsync(Register("abc")));
        Assert.Equal("INVALID_EMAIL", ex.Code);
        Assert.Empty(_h.Accounts.Accounts);
    }

    [Fact, UnitCase("FN-001-02", "UTCID06", "A", Pre = "No token with this value", Input = "well-formed 43-character token never issued",
        Return = "No account changed", Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN001_02_UTCID06_VerifyEmail_UnknownToken_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().VerifyEmailAsync(new string('a', 43)));
        Assert.Equal("INVALID_ACTION_TOKEN", ex.Code);
    }

    [Fact, UnitCase("FN-001-02", "UTCID07", "B", Pre = "Account PENDING_VERIFICATION", Input = "token of 42 characters (required 43)",
        Return = "Account stays PENDING_VERIFICATION", Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN001_02_UTCID07_VerifyEmail_ShortToken_Rejected()
    {
        var service = _h.Lifecycle();
        var registered = await service.RegisterAsync(Register());
        var ex = await Assert.ThrowsAsync<IamException>(() => service.VerifyEmailAsync(_h.Sender.Sent[0].Token[..42]));
        Assert.Equal("INVALID_ACTION_TOKEN", ex.Code);
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }

    [Fact, UnitCase("FN-001-02", "UTCID08", "A", Pre = "Registered account was suspended before verifying", Input = "valid verification token",
        Return = "Account stays SUSPENDED", Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN001_02_UTCID08_VerifyEmail_SuspendedAccount_Rejected()
    {
        var service = _h.Lifecycle();
        var registered = await service.RegisterAsync(Register());
        _h.Accounts.Accounts[registered.AccountId].Status = AccountStatus.SUSPENDED;
        var ex = await Assert.ThrowsAsync<IamException>(() => service.VerifyEmailAsync(_h.Sender.Sent[0].Token));
        Assert.Equal("INVALID_ACTION_TOKEN", ex.Code);
        Assert.Equal(AccountStatus.SUSPENDED, _h.Accounts.Accounts[registered.AccountId].Status);
    }

    [Fact, UnitCase("FN-001-02", "UTCID09", "A", Pre = "No account with this email", Input = "resend for unknown@bizconnect.test",
        Return = "Nothing sent; no error (anti-enumeration)")]
    public async Task FN001_02_UTCID09_Resend_UnknownEmail_IsSilent()
    {
        await _h.Lifecycle().ResendVerificationAsync("unknown@bizconnect.test");
        Assert.Empty(_h.Sender.Sent);
        Assert.Empty(_h.Accounts.Tokens);
    }

    [Fact, UnitCase("FN-001-02", "UTCID10", "A", Pre = "Account already ACTIVE and verified", Input = "resend for owner@bizconnect.test",
        Return = "No verification token issued")]
    public async Task FN001_02_UTCID10_Resend_AlreadyVerified_NoToken()
    {
        _h.Accounts.Seed();
        await _h.Lifecycle().ResendVerificationAsync("owner@bizconnect.test");
        Assert.Empty(_h.Sender.Sent);
    }

    [Fact, UnitCase("FN-001-02", "UTCID11", "B", Pre = "Token issued at T0; cooldown 1 minute", Input = "resend exactly at T0+60s",
        Return = "New token sent (cooldown elapsed)")]
    public async Task FN001_02_UTCID11_Resend_AtCooldownEdge_IssuesToken()
    {
        var service = _h.Lifecycle();
        await service.RegisterAsync(Register());
        _h.Clock.Now = FixedClock.T0.AddSeconds(60);
        await service.ResendVerificationAsync(" NEW@bizconnect.test ");
        Assert.Equal(2, _h.Sender.Sent.Count);
    }

    [Fact, UnitCase("FN-003-01", "UTCID06", "A", Pre = "ACTIVE verified account", Input = "reset with token 'short' (malformed)",
        Return = "Password unchanged", Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN003_01_UTCID06_ResetPassword_MalformedToken_Rejected()
    {
        var account = _h.Accounts.Seed();
        var ex = await Assert.ThrowsAsync<IamException>(() =>
            _h.Lifecycle().ResetPasswordAsync(new ResetPasswordRequest { Token = "short", NewPassword = "NewPass2@" }));
        Assert.Equal("INVALID_ACTION_TOKEN", ex.Code);
        Assert.Equal("H:Password1!", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }

    [Fact, UnitCase("FN-003-01", "UTCID07", "B", Pre = "Reset token issued", Input = "newPassword='Ab1!xyz' (7 chars, minimum 8)",
        Return = "Password unchanged; token still usable", Exception = "IamException PASSWORD_TOO_SHORT")]
    public async Task FN003_01_UTCID07_ResetPassword_TooShort_Rejected()
    {
        var account = _h.Accounts.Seed();
        var service = _h.Lifecycle();
        await service.ForgotPasswordAsync(account.Email);
        var ex = await Assert.ThrowsAsync<IamException>(() =>
            service.ResetPasswordAsync(new ResetPasswordRequest { Token = _h.Sender.Sent[0].Token, NewPassword = "Ab1!xyz" }));
        Assert.Equal("PASSWORD_TOO_SHORT", ex.Code);
        Assert.Null(_h.Accounts.Tokens[0].ConsumedAt);
    }
}
