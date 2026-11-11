using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CastVote;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-02 Cast a vote and view participation status
public sealed class CastVoteTests
{
    private readonly VotingStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public CastVoteTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact, UnitCase("FN-046-02", "UTCID01", "N", Pre = "Voting session OPEN; member eligible", Input = "Cast a vote for option 1",
        Return = "Vote accepted at the current time; ballot recorded with the resolved membership and option", Exception = "None")]
    public async Task FN046_02_UTCID01_PassesResolvedMembershipAndOptionToBallotBoundary()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);
        var option = s.Options.First().VotingOptionId;

        var result = await new CastVoteCommandHandler(requests, clock, unit, store).Handle(new(TestData.Tenant, s.VotingSessionId, new(option)), default);

        Assert.True(result.Accepted);
        Assert.Equal(TestData.Now, result.VotedAt);
        var q = Assert.IsType<BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot.RecordBallotCommand>(requests.Calls[1]);

        Assert.Equal(TestData.Membership, q.MembershipId);
        Assert.Equal(option, q.OptionId);
        Assert.Equal(1, store.Saves);
    }
}
