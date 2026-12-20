using BizConnect.IAM.Application.Features.Authentication.Commands.Logout;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.Logout;

/// <summary>
/// Sign out the current session only. Repeating the request must not reactivate it.
/// </summary>
[Trait("Scope", "Core")]
public sealed class LogoutCommandHandlerTests
{
    private readonly IamHarness _h = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task SignOutClosesCurrentSessionOnly()
    {
        var account = _h.Accounts.Seed();
        var s1 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        var s2 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);

        await new LogoutCommandHandler(_h.SessionActions()).Handle(new(account.AccountId, s1.SessionId), default);

        Assert.NotNull(s1.RevokedAt);
        Assert.Null(s2.RevokedAt);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task UnknownSessionIsNotFound()
    {
        var account = _h.Accounts.Seed();
        return Expect.Failure(() => new LogoutCommandHandler(_h.SessionActions()).Handle(new(account.AccountId, Guid.NewGuid()), default), "RESOURCE_NOT_FOUND");
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RepeatingLogoutKeepsSessionRevoked()
    {
        var account = _h.Accounts.Seed();
        var s1 = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        var handler = new LogoutCommandHandler(_h.SessionActions());
        await handler.Handle(new(account.AccountId, s1.SessionId), default);
        await handler.Handle(new(account.AccountId, s1.SessionId), default);
        Assert.NotNull(s1.RevokedAt);
    }
}
