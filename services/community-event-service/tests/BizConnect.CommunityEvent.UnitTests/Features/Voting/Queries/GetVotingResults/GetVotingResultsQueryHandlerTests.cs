using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingResults;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetVotingResults;

public sealed class GetVotingResultsQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetVotingResultsQueryHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact]
    public async Task AggregatesHistoricalResultsUnderReadLock()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        boundary.Enabled = false;
        store.Result = new(2, new Dictionary<Guid, long> { [s.Options.First().VotingOptionId] = 1 });

        var result = await new GetVotingResultsQueryHandler(store, access, boundary, store).Handle(new(TestData.Tenant, s.VotingSessionId), default);

        Assert.Equal(1, result.TotalVotesCast);
        Assert.Equal(50, result.TurnoutPercentage);
        Assert.True(result.Recognized);
        Assert.Equal(1, store.ReadLocks);
        Assert.Equal(0, store.Saves);
    }

    [Fact]
    public async Task ResultsRequireVotingReadPermission()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => new GetVotingResultsQueryHandler(store, access, boundary, store).Handle(new(TestData.Tenant, s.VotingSessionId), default));
        Assert.Equal(0, store.ReadLocks);
    }
}
