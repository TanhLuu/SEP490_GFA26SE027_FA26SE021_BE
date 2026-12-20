using BizConnect.IAM.Application.Features.Authentication.Commands.LogoutAll;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.LogoutAll;

/// <summary>
/// Revoke every open session of this account, including the case where none remain.
/// </summary>
[Trait("Scope", "Core")]
public sealed class LogoutAllCommandHandlerTests
{
    private readonly IamHarness _h = new();

    [Fact]
    public async Task ClosesEverySessionOfTheAccount()
    {
        var account = _h.Accounts.Seed();
        var other = _h.Accounts.Seed("other@bizconnect.test");
        var first = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        var second = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        var foreign = _h.Auth.OpenSession(other.AccountId, FixedClock.T0);

        await new LogoutAllCommandHandler(_h.SessionActions()).Handle(new(account.AccountId), default);

        Assert.NotNull(first.RevokedAt);
        Assert.NotNull(second.RevokedAt);
        Assert.Null(foreign.RevokedAt);
    }

    [Fact]
    public async Task AccountWithNoSessionsSucceedsSafely()
    {
        var account = _h.Accounts.Seed();
        await new LogoutAllCommandHandler(_h.SessionActions()).Handle(new(account.AccountId), default);
        Assert.Empty(_h.Auth.Sessions);
    }

    [Fact]
    public Task EmptyAccountGuidIsNotFound() =>
        Expect.Failure(() => new LogoutAllCommandHandler(_h.SessionActions()).Handle(new(Guid.Empty), default), "RESOURCE_NOT_FOUND");
}
