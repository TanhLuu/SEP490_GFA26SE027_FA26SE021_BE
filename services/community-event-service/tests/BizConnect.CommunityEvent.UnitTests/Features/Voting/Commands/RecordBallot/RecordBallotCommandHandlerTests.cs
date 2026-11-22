using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.RecordBallot;

public sealed class RecordBallotCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly TestRequests requests = new();
    public RecordBallotCommandHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<bool> Record(RecordBallotCommand request, CancellationToken ct = default) =>
        new RecordBallotCommandHandler(store).Handle(request, ct);

    [Fact]
    public async Task RecordsSingleBallotAndParticipation()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        var result = await Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, TestData.Now));

        Assert.True(result);
        Assert.True(Assert.Single(store.Participation).HasVoted);
        Assert.Single(store.Ballots);
    }

    [Fact]
    public async Task RejectsSecondVote()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);
        var h = new RecordBallotCommandHandler(store);
        var request = new RecordBallotCommand(s, TestData.Membership, s.Options.First().VotingOptionId, TestData.Now);

        await h.Handle(request, default);

        await Assert.ThrowsAsync<ConflictException>(() => h.Handle(request, default));
        Assert.Single(store.Ballots);
    }

    [Fact]
    public async Task RejectsAtClosingInstant()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, s.ClosesAt)));
        Assert.Empty(store.Ballots);
        Assert.False(store.Participation[0].HasVoted);
    }

    [Fact]
    public async Task MemberOutsideSnapshotCannotVote()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<ForbiddenException>(() => Record(new(s, Guid.NewGuid(), s.Options.First().VotingOptionId, TestData.Now)));
        Assert.Empty(store.Ballots);
    }

    [Fact]
    public async Task UnknownOptionIsRejected()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<ArgumentException>(() => Record(new(s, TestData.Membership, Guid.NewGuid(), TestData.Now)));
        Assert.Empty(store.Ballots);
        Assert.False(store.Participation[0].HasVoted);
    }

    [Fact]
    public async Task ClosedSessionRejectsBallot()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, TestData.Now)));
        Assert.Empty(store.Ballots);
    }

    [Fact]
    public async Task AcceptsJustBeforeClosing()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        Assert.True(await Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, s.ClosesAt.AddTicks(-1))));
        Assert.Single(store.Ballots);
        Assert.True(store.Participation[0].HasVoted);
    }
}
