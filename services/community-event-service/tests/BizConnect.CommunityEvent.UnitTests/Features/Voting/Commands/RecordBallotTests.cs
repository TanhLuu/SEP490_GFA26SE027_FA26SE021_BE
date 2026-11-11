using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-02 Cast a vote and view participation status
public sealed class RecordBallotTests
{
    private readonly VotingStore store = new();
    private readonly TestRequests requests = new();
    public RecordBallotTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<bool> Record(RecordBallotCommand request, CancellationToken ct = default) =>
        new RecordBallotCommandHandler(store).Handle(request, ct);

    [Fact, UnitCase("FN-046-02", "UTCID02", "N", Pre = "Voting session OPEN; membership in the eligibility snapshot", Input = "Record a ballot for option 1",
        Return = "One ballot stored; participation marked HasVoted", Exception = "None")]
    public async Task FN046_02_UTCID02_RecordsSingleBallotAndParticipation()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        var result = await Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, TestData.Now));

        Assert.True(result);
        Assert.True(Assert.Single(store.Participation).HasVoted);
        Assert.Single(store.Ballots);
    }

    [Fact, UnitCase("FN-046-02", "UTCID06", "A", Pre = "Member has already voted in the session", Input = "Record a second ballot",
        Return = "Still one ballot", Exception = "ConflictException")]
    public async Task FN046_02_UTCID06_RejectsSecondVote()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);
        var h = new RecordBallotCommandHandler(store);
        var request = new RecordBallotCommand(s, TestData.Membership, s.Options.First().VotingOptionId, TestData.Now);

        await h.Handle(request, default);

        await Assert.ThrowsAsync<ConflictException>(() => h.Handle(request, default));
        Assert.Single(store.Ballots);
    }

    [Fact, UnitCase("FN-046-02", "UTCID10", "B", Pre = "Voting session OPEN until ClosesAt", Input = "Record a ballot exactly at ClosesAt",
        Return = "No ballot; participation unchanged", Exception = "VotingStateException")]
    public async Task FN046_02_UTCID10_RejectsAtClosingInstant()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, s.ClosesAt)));
        Assert.Empty(store.Ballots);
        Assert.False(store.Participation[0].HasVoted);
    }

    [Fact, UnitCase("FN-046-02", "UTCID07", "A", Pre = "Open session; membership not in the eligibility snapshot", Input = "RecordBallot for that membership",
        Return = "No ballot or participation", Exception = "ForbiddenException")]
    public async Task FN046_02_UTCID07_MemberOutsideSnapshotCannotVote()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<ForbiddenException>(() => Record(new(s, Guid.NewGuid(), s.Options.First().VotingOptionId, TestData.Now)));
        Assert.Empty(store.Ballots);
    }

    [Fact, UnitCase("FN-046-02", "UTCID08", "A", Pre = "Open session; eligible member", Input = "RecordBallot with an option of another session",
        Return = "No ballot; participation unchanged", Exception = "ArgumentException (invalid voting option)")]
    public async Task FN046_02_UTCID08_UnknownOptionIsRejected()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<ArgumentException>(() => Record(new(s, TestData.Membership, Guid.NewGuid(), TestData.Now)));
        Assert.Empty(store.Ballots);
        Assert.False(store.Participation[0].HasVoted);
    }

    [Fact, UnitCase("FN-046-02", "UTCID09", "A", Pre = "Session already CLOSED", Input = "RecordBallot by an eligible member",
        Return = "No ballot", Exception = "VotingStateException")]
    public async Task FN046_02_UTCID09_ClosedSessionRejectsBallot()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, TestData.Now)));
        Assert.Empty(store.Ballots);
    }

    [Fact, UnitCase("FN-046-02", "UTCID11", "B", Pre = "Open session closing at T", Input = "RecordBallot one tick before T",
        Return = "Ballot recorded; member marked as voted", Exception = "None")]
    public async Task FN046_02_UTCID11_AcceptsJustBeforeClosing()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        Assert.True(await Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, s.ClosesAt.AddTicks(-1))));
        Assert.Single(store.Ballots);
        Assert.True(store.Participation[0].HasVoted);
    }
}
