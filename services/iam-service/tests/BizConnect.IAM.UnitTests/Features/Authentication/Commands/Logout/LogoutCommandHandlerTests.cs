using BizConnect.IAM.Application.Features.Authentication.Commands.Logout;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.Logout;

public sealed class LogoutCommandHandlerTests
{
    private readonly IamHarness _h = new();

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
}
