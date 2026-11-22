using BizConnect.IAM.Application.Features.Accounts.Commands.ChangePassword;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.ChangePassword;

public sealed class ChangePasswordCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task Change(Guid account, string current, string next) =>
        new ChangePasswordCommandHandler(_h.Accounts, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(account, new ChangePasswordRequest { CurrentPassword = current, NewPassword = next }), default);

    [Fact]
    public async Task ChangesPassword()
    {
        var account = _h.Accounts.Seed();

        await Change(account.AccountId, "Password1!", "NewPass2@");

        Assert.Equal("H:NewPass2@", _h.Accounts.Credentials[account.AccountId].PasswordHash);
        Assert.Equal(2, _h.Accounts.Credentials[account.AccountId].CredentialVersion);
    }

    [Fact]
    public Task CurrentPasswordMustMatch() => Expect.Failure(() => Change(_h.Accounts.Seed().AccountId, "Wrong1!x", "NewPass2@"), "CURRENT_PASSWORD_INVALID");

    [Fact]
    public Task PasswordOver128IsRejected() =>
        Expect.Failure(() => Change(_h.Accounts.Seed().AccountId, "Password1!", "Aa1!" + new string('x', 125)), "PASSWORD_TOO_LONG");
}
