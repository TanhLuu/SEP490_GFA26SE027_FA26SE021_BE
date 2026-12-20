using BizConnect.IAM.Application.Features.Accounts.Commands.ChangePassword;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.ChangePassword;

/// <summary>
/// Current credentials must match before the hash and credential version change. Check both password length
/// boundaries.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ChangePasswordCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task Change(Guid account, string current, string next) =>
        new ChangePasswordCommandHandler(_h.Accounts, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(account, new ChangePasswordRequest { CurrentPassword = current, NewPassword = next }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ChangesPassword()
    {
        var account = _h.Accounts.Seed();

        var stamp = _h.Accounts.States[account.AccountId].SecurityStamp;
        await Change(account.AccountId, "Password1!", "NewPass2@");
        Assert.NotEqual(stamp, _h.Accounts.States[account.AccountId].SecurityStamp);
        Assert.Contains(account.AccountId, _h.Accounts.SessionRevocations);

        Assert.Equal("H:NewPass2@", _h.Accounts.Credentials[account.AccountId].PasswordHash);
        Assert.Equal(2, _h.Accounts.Credentials[account.AccountId].CredentialVersion);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CurrentPasswordMustMatch()
    {
        var id = _h.Accounts.Seed().AccountId;
        var before = _h.Accounts.Credentials[id];
        var original = (before.PasswordHash, before.CredentialVersion);

        await Expect.Failure(() => Change(id, "Wrong1!x", "NewPass2@"), "CURRENT_PASSWORD_INVALID");

        var after = _h.Accounts.Credentials[id];
        Assert.Equal(original, (after.PasswordHash, after.CredentialVersion));
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task SixteenCharactersAreAccepted()
    {
        var account = _h.Accounts.Seed();

        await Change(account.AccountId, "Password1!", "Aa1!xxxxxxxxxxxx");

        Assert.Equal("H:Aa1!xxxxxxxxxxxx", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }
}
