using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingResults;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries;

// FN-046-03 View aggregated results
public sealed class GetVotingResultsTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetVotingResultsTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact, UnitCase("FN-046-03", "UTCID01", "N", Pre = "Valid stored state", Input = "GetVotingResults: aggregates Historical Results Under Read Lock",
        Return = "Aggregates Historical Results Under Read Lock", Exception = "None")]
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

    [Fact, UnitCase("FN-046-03", "UTCID04", "A", Pre = "Caller lacks VOTING_READ", Input = "GetVotingResults",
        Return = "No aggregate read", Exception = "ForbiddenException")]
    public async Task FN046_03_UTCID04_ResultsRequireVotingReadPermission()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => new GetVotingResultsQueryHandler(store, access, boundary, store).Handle(new(TestData.Tenant, s.VotingSessionId), default));
        Assert.Equal(0, store.ReadLocks);
    }

    [Fact, UnitCase("FN-046-03", "UTCID05", "A", Pre = "One closed session", Input = "GetVotingResults for an unknown session id",
        Return = "No results", Exception = "NotFoundException")]
    public async Task FN046_03_UTCID05_UnknownSessionIsNotFound()
    {
        store.Seed(VotingData.Session(VotingSessionStatus.CLOSED));

        await Assert.ThrowsAsync<NotFoundException>(() => new GetVotingResultsQueryHandler(store, access, boundary, store).Handle(new(TestData.Tenant, Guid.NewGuid()), default));
    }

    [Fact, UnitCase("FN-046-03", "UTCID06", "B", Pre = "Closed session with zero eligible voters and no ballots", Input = "GetVotingResults",
        Return = "Turnout 0% and result not recognized (no division by zero)", Exception = "None")]
    public async Task FN046_03_UTCID06_ZeroEligibleGivesZeroTurnout()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        store.Result = new(0, new Dictionary<Guid, long>());

        var result = await new GetVotingResultsQueryHandler(store, access, boundary, store).Handle(new(TestData.Tenant, s.VotingSessionId), default);

        Assert.Equal((0L, 0m), (result.TotalVotesCast, result.TurnoutPercentage));
        Assert.False(result.Recognized);
    }
}
