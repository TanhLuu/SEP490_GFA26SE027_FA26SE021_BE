using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authentication.Queries.GetMySessions;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Queries.GetMySessions;

public sealed class GetMySessionsQueryHandlerTests
{
    private readonly IamHarness _h = new();

    private Task<IReadOnlyList<SessionView>> Sessions(Guid account, Guid current, int page = 1, int size = 20) =>
        new GetMySessionsQueryHandler(_h.Auth).Handle(new(account, current, page, size), default);

    [Fact]
    public async Task ListsOpenSessionsAndMarksCurrent()
    {
        var account = _h.Accounts.Seed();
        var current = _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0);
        _h.Auth.OpenSession(account.AccountId, FixedClock.T0).RevokedAt = FixedClock.T0;

        var sessions = await Sessions(account.AccountId, current.SessionId);

        Assert.Equal(2, sessions.Count);
        Assert.Single(sessions, s => s.IsCurrent);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public Task InvalidPageIsRejected(int page, int size) =>
        Expect.Failure(() => Sessions(Guid.NewGuid(), Guid.NewGuid(), page, size), "INVALID_PAGINATION");
}
