using BizConnect.IAM.Application.Features.Authentication.Commands.CompleteInitialPassword;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.CompleteInitialPassword;

/// <summary>
/// The first permanent password must meet policy and differ from the temporary password.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CompleteInitialPasswordCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private (Account Account, Session Session) PendingInitial()
    {
        var account = _h.Accounts.Seed(mustChange: true, source: AccountCreationSource.INVITATION, password: "Temp1!aaaa");
        var session = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Challenges.Identity = new MfaChallengeIdentity(account.AccountId, session.SessionId, _h.Accounts.States[account.AccountId].SecurityStamp, "PASSWORD_CHANGE");
        return (account, session);
    }

    private Task CompleteInitial(string password) =>
        new CompleteInitialPasswordCommandHandler(_h.Accounts, _h.Auth, _h.Challenges, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new InitialPasswordRequest { ChallengeToken = "challenge:PASSWORD_CHANGE", NewPassword = password }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task SetsOwnPassword()
    {
        var (account, _) = PendingInitial();

        await CompleteInitial("MyOwn2@pass");

        Assert.False(_h.Accounts.Credentials[account.AccountId].MustChangePassword);
        Assert.Equal("H:MyOwn2@pass", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task TemporaryPasswordCannotBeKept()
    {
        var (account, _) = PendingInitial();

        await Expect.Failure(() => CompleteInitial("Temp1!aaaa"), "PASSWORD_UNCHANGED");
        Assert.True(_h.Accounts.Credentials[account.AccountId].MustChangePassword);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task WeakPasswordIsRejectedAtBoundary()
    {
        PendingInitial();
        await Assert.ThrowsAnyAsync<Exception>(() => CompleteInitial("short"));
    }
}
