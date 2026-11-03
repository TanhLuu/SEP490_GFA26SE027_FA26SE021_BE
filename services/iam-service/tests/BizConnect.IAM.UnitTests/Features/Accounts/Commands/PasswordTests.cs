using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Accounts.Commands.ChangePassword;
using BizConnect.IAM.Application.Features.Accounts.Commands.ForgotPassword;
using BizConnect.IAM.Application.Features.Accounts.Commands.ResetPassword;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands;

public sealed class PasswordTests
{
    private readonly IamHarness _h = new();

    private Task Forgot(string email) => new ForgotPasswordCommandHandler(_h.AccountActions()).Handle(new(new EmailRequest { Email = email }), default);

    private Task Reset(string token, string password = "NewPass2@") =>
        new ResetPasswordCommandHandler(_h.Accounts, _h.Tokens, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new ResetPasswordRequest { Token = token, NewPassword = password }), default);

    private Task Change(Guid account, string current, string next) =>
        new ChangePasswordCommandHandler(_h.Accounts, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(account, new ChangePasswordRequest { CurrentPassword = current, NewPassword = next }), default);

    // FN-003-01 Request and complete password recovery
    [Fact, UnitCase("FN-003-01", "UTCID01", "N", Pre = "ACTIVE verified account", Input = "forgot password for owner@bizconnect.test", Return = "Reset link emailed",
        Log = "PasswordResetRequested")]
    public async Task FN003_01_UTCID01_ForgotPasswordSendsLink()
    {
        _h.Accounts.Seed();

        await Forgot("owner@bizconnect.test");

        Assert.Single(_h.Sender.Sent, s => s.Purpose == AccountActionTokenPurpose.PASSWORD_RESET);
    }

    [Fact, UnitCase("FN-003-01", "UTCID02", "A", Pre = "No account with this email", Input = "forgot password for unknown@bizconnect.test",
        Return = "Nothing sent; same answer (no account enumeration)")]
    public async Task FN003_01_UTCID02_UnknownEmailIsSilent()
    {
        await Forgot("unknown@bizconnect.test");

        Assert.Empty(_h.Sender.Sent);
    }

    [Fact, UnitCase("FN-003-01", "UTCID03", "N", Pre = "Reset link issued", Input = "link; new password NewPass2@",
        Return = "Password replaced; all sessions revoked; security stamp rotated", Log = "PasswordResetCompleted")]
    public async Task FN003_01_UTCID03_ResetReplacesPassword()
    {
        var account = _h.Accounts.Seed();
        var stamp = _h.Accounts.States[account.AccountId].SecurityStamp;
        await Forgot(account.Email);

        await Reset(_h.Sender.Sent[0].Token);

        Assert.Equal("H:NewPass2@", _h.Accounts.Credentials[account.AccountId].PasswordHash);
        Assert.NotEqual(stamp, _h.Accounts.States[account.AccountId].SecurityStamp);
        Assert.Contains(account.AccountId, _h.Accounts.SessionRevocations);
    }

    [Fact, UnitCase("FN-003-01", "UTCID04", "B", Pre = "Reset link issued 30 minutes ago (valid 30 min)", Input = "link at expiry", Return = "Password unchanged",
        Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN003_01_UTCID04_LinkExpiresAfter30Minutes()
    {
        var account = _h.Accounts.Seed();
        await Forgot(account.Email);
        _h.Clock.Now = FixedClock.T0.AddMinutes(30);

        await Expect.Failure(() => Reset(_h.Sender.Sent[0].Token), "INVALID_ACTION_TOKEN");
        Assert.Equal("H:Password1!", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }

    [Fact, UnitCase("FN-003-01", "UTCID05", "A", Pre = "SUSPENDED account", Input = "forgot password for that email", Return = "Nothing sent")]
    public async Task FN003_01_UTCID05_SuspendedAccountGetsNoLink()
    {
        _h.Accounts.Seed(status: AccountStatus.SUSPENDED);

        await Forgot("owner@bizconnect.test");

        Assert.Empty(_h.Sender.Sent);
    }

    // FN-003-02 Change password while signed in
    [Fact, UnitCase("FN-003-02", "UTCID01", "N", Pre = "Signed-in ACTIVE account, password Password1!", Input = "current Password1!; new NewPass2@",
        Return = "Password changed; credential version 2", Log = "PasswordChanged")]
    public async Task FN003_02_UTCID01_ChangesPassword()
    {
        var account = _h.Accounts.Seed();

        await Change(account.AccountId, "Password1!", "NewPass2@");

        Assert.Equal("H:NewPass2@", _h.Accounts.Credentials[account.AccountId].PasswordHash);
        Assert.Equal(2, _h.Accounts.Credentials[account.AccountId].CredentialVersion);
    }

    [Fact, UnitCase("FN-003-02", "UTCID02", "A", Pre = "Signed-in ACTIVE account", Input = "wrong current password", Return = "Unchanged", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public Task FN003_02_UTCID02_CurrentPasswordMustMatch() => Expect.Failure(() => Change(_h.Accounts.Seed().AccountId, "Wrong1!x", "NewPass2@"), "CURRENT_PASSWORD_INVALID");

    [Fact, UnitCase("FN-003-02", "UTCID03", "A", Pre = "Signed-in ACTIVE account", Input = "new password same as current", Return = "Unchanged", Exception = "IamException PASSWORD_UNCHANGED")]
    public Task FN003_02_UTCID03_NewPasswordMustDiffer() => Expect.Failure(() => Change(_h.Accounts.Seed().AccountId, "Password1!", "Password1!"), "PASSWORD_UNCHANGED");

    [Fact, UnitCase("FN-003-02", "UTCID04", "B", Pre = "Signed-in ACTIVE account", Input = "new password of 129 characters (max 128)", Return = "Unchanged",
        Exception = "IamException PASSWORD_TOO_LONG")]
    public Task FN003_02_UTCID04_PasswordOver128IsRejected() =>
        Expect.Failure(() => Change(_h.Accounts.Seed().AccountId, "Password1!", "Aa1!" + new string('x', 125)), "PASSWORD_TOO_LONG");
}
