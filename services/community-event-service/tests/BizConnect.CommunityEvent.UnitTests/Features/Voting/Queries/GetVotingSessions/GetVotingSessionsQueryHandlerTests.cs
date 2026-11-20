using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSessions;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetVotingSessions;

public sealed class GetVotingSessionsQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();

    private Task<PageResult<VotingSummary>> List(string? status = null) =>
        new GetVotingSessionsQueryHandler(store, new TestClock(), access, boundary).Handle(new(TestData.Tenant, new PageRequest(), status), default);

    [Fact]
    public async Task AdministratorSeesAllSessions()
    {
        store.Seed(VotingData.Session());
        store.Seed(VotingData.Session(VotingSessionStatus.OPEN));

        Assert.Equal(2, (await List()).TotalCount);
        Assert.Null(store.LastMembership);
    }

    [Fact]
    public async Task StatusFilterIsApplied()
    {
        store.Seed(VotingData.Session());
        store.Seed(VotingData.Session(VotingSessionStatus.OPEN));

        Assert.Equal(VotingSessionStatus.OPEN, Assert.Single((await List("OPEN")).Items).Status);
    }

    [Fact]
    public Task UnknownStatusIsRejected() => Assert.ThrowsAsync<ArgumentException>(() => List("PAUSED"));

    [Fact]
    public Task MemberWithoutReadPermissionIsRefused()
    {
        access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(() => List());
    }
}
