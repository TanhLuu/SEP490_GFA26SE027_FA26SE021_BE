using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingResults;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries;

// FN-046-03 View participation and aggregated results
public sealed class GetVotingResultsTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetVotingResultsTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact, UnitCase("FN-046-03", "UTCID01", "N", Pre = "Closed session; 2 eligible members, 1 ballot", Input = "View voting results",
        Return = "1 vote cast, turnout 50%, result recognized; read under lock; nothing saved", Exception = "None")]
    public async Task FN046_03_UTCID01_AggregatesHistoricalResultsUnderReadLock()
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

    [Fact, UnitCase("FN-046-03", "UTCID02", "A", Pre = "Caller lacks VOTING_READ", Input = "GetVotingResults",
        Return = "No aggregate read", Exception = "ForbiddenException")]
    public async Task FN046_03_UTCID02_ResultsRequireVotingReadPermission()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => new GetVotingResultsQueryHandler(store, access, boundary, store).Handle(new(TestData.Tenant, s.VotingSessionId), default));
        Assert.Equal(0, store.ReadLocks);
    }

}
