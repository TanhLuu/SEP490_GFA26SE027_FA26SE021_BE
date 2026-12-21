using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingResults;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetVotingResults;

/// <summary>Organizers can read historical results calculated from the fixed voter list.</summary>
[Trait("Scope", "Core")]
public sealed class GetVotingResultsQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();

    [Trait("Type", "N")]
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

    [Trait("Type", "N")]
    [Theory]
    [InlineData(1, 0, false, false)]
    [InlineData(1, 1, true, false)]
    [InlineData(2, 1, true, true)]
    public async Task TurnoutAndSimpleMajorityAreIndependent(int yes, int no, bool quorum, bool winner)
    {
        // Half of three voters requires two ballots. A tied vote meets turnout but has no majority.
        var session = VotingData.Session(VotingSessionStatus.CLOSED);
        session.MinimumTurnoutPercent = 50m;
        store.Seed(session);
        var options = session.Options.ToArray();
        store.Result = new(3, new Dictionary<Guid, long>
        {
            [options[0].VotingOptionId] = yes,
            [options[1].VotingOptionId] = no
        });

        var result = await new GetVotingResultsQueryHandler(store, access, boundary, store)
            .Handle(new(TestData.Tenant, session.VotingSessionId), default);

        Assert.Equal(2, result.RequiredVotes);
        Assert.Equal(quorum, result.QuorumReached);
        Assert.Equal(quorum, result.Recognized);
        if (!quorum)
            Assert.Null(result.Decision);
        else if (winner)
            Assert.Equal(options[0].VotingOptionId, Assert.Single(result.Decision!.QualifyingOptionIds));
        else
            Assert.Empty(result.Decision!.QualifyingOptionIds);
    }
}
