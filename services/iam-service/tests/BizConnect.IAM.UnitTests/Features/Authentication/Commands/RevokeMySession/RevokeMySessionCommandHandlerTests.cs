using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMySession;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.RevokeMySession;

/// <summary>
/// Only the session owner may revoke it. Check foreign and missing session IDs.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RevokeMySessionCommandHandlerTests
{
    private readonly IamHarness _h = new();
    private Task RevokeSession(Guid account, Guid session) => new RevokeMySessionCommandHandler(_h.SessionActions()).Handle(new(account, session), default);

    [Fact]
    public Task CannotRevokeForeignSession()
    {
        var me = _h.Accounts.Seed();
        var foreign = _h.Auth.OpenSession(_h.Accounts.Seed("other@bizconnect.test").AccountId, FixedClock.T0);
        return Expect.Failure(() => RevokeSession(me.AccountId, foreign.SessionId), "RESOURCE_NOT_FOUND");
    }

    [Fact]
    public async Task RevokesOwnSession()
    {
        var me = _h.Accounts.Seed();
        var own = _h.Auth.OpenSession(me.AccountId, FixedClock.T0);
        await RevokeSession(me.AccountId, own.SessionId);
        Assert.NotNull(own.RevokedAt);
    }

    [Fact]
    public Task EmptySessionGuidIsNotFound()
    {
        var me = _h.Accounts.Seed();
        return Expect.Failure(() => RevokeSession(me.AccountId, Guid.Empty), "RESOURCE_NOT_FOUND");
    }
}
