using BizConnect.IAM.Application.Features.Accounts.Commands.ForgotPassword;
using BizConnect.IAM.Application.Features.Accounts.Commands.ResetPassword;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.ResetPassword;

/// <summary>
/// A reset code expires after 30 minutes and locks after five incorrect attempts.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ResetPasswordCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task Forgot(string email) => new ForgotPasswordCommandHandler(_h.AccountActions()).Handle(new(new EmailRequest { Email = email }), default);

    private Task Reset(string email, string code, string password = "NewPass2@") =>
        new ResetPasswordCommandHandler(_h.Accounts, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new ResetPasswordRequest { Email = email, Code = code, NewPassword = password }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ResetReplacesPassword()
    {
        var account = _h.Accounts.Seed();
        var stamp = _h.Accounts.States[account.AccountId].SecurityStamp;
        await Forgot(account.Email);
        Assert.Matches("^[0-9]{6}$", _h.Sender.Sent[0].Token);

        await Reset(account.Email, _h.Sender.Sent[0].Token);

        Assert.Equal("H:NewPass2@", _h.Accounts.Credentials[account.AccountId].PasswordHash);
        Assert.NotEqual(stamp, _h.Accounts.States[account.AccountId].SecurityStamp);
        Assert.Contains(account.AccountId, _h.Accounts.SessionRevocations);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task CodeExpiresAfter30Minutes()
    {
        var account = _h.Accounts.Seed();
        await Forgot(account.Email);
        _h.Clock.Now = FixedClock.T0.AddMinutes(30);

        await Expect.Failure(() => Reset(account.Email, _h.Sender.Sent[0].Token), "INVALID_VERIFICATION_CODE");
        Assert.Equal("H:Password1!", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task FiveWrongCodesLockTheCode()
    {
        var account = _h.Accounts.Seed();
        await Forgot(account.Email);
        var code = _h.Sender.Sent[0].Token;
        var wrong = code == "000000" ? "111111" : "000000";
        for (var i = 0; i < 4; i++) await Expect.Failure(() => Reset(account.Email, wrong), "INVALID_VERIFICATION_CODE");

        await Expect.Failure(() => Reset(account.Email, wrong), "VERIFICATION_CODE_LOCKED");
        await Expect.Failure(() => Reset(account.Email, code), "INVALID_VERIFICATION_CODE");
        Assert.Equal("H:Password1!", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }
}
