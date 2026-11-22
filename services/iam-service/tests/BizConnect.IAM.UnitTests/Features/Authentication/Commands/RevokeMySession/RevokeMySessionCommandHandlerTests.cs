using BizConnect.IAM.Application.Features.Authentication.Commands.RevokeMySession;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.RevokeMySession;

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
}
