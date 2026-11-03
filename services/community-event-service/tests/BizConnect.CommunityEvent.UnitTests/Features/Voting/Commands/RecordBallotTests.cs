using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-02 Cast vote and view participation status
public sealed class RecordBallotTests
{
    private readonly VotingStore store = new();
    private readonly TestRequests requests = new();
    public RecordBallotTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<bool> Record(RecordBallotCommand request, CancellationToken ct = default) =>
        new RecordBallotCommandHandler(store).Handle(request, ct);

    [Fact, UnitCase("FN-046-02", "UTCID02", "N", Pre = "Valid stored state", Input = "RecordBallot: records Single Ballot And Participation",
        Return = "Records Single Ballot And Participation", Exception = "None")]
    public async Task FN046_02_UTCID02_RecordsSingleBallotAndParticipation()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        var result = await Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, TestData.Now));

        Assert.True(result);
        Assert.True(Assert.Single(store.Participation).HasVoted);
        Assert.Single(store.Ballots);
    }

    [Fact, UnitCase("FN-046-02", "UTCID03", "A", Pre = "Valid stored state", Input = "RecordBallot: rejects Second Vote",
        Return = "No result; mutation is rejected", Exception = "ConflictException")]
    public async Task FN046_02_UTCID03_RejectsSecondVote()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);
        var h = new RecordBallotCommandHandler(store);
        var request = new RecordBallotCommand(s, TestData.Membership, s.Options.First().VotingOptionId, TestData.Now);

        await h.Handle(request, default);

        await Assert.ThrowsAsync<ConflictException>(() => h.Handle(request, default));
        Assert.Single(store.Ballots);
    }

    [Fact, UnitCase("FN-046-02", "UTCID04", "B", Pre = "Valid stored state", Input = "RecordBallot: rejects At Closing Instant",
        Return = "No result; mutation is rejected", Exception = "VotingStateException")]
    public async Task FN046_02_UTCID04_RejectsAtClosingInstant()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, s.ClosesAt)));
        Assert.Empty(store.Ballots);
        Assert.False(store.Participation[0].HasVoted);
    }
}
