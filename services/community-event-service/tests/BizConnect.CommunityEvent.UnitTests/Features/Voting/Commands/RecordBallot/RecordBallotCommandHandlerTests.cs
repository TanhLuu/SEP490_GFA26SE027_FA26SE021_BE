using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.RecordBallot;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.RecordBallot;

/// <summary>Only listed voters can cast a single ballot before the closing instant.</summary>
[Trait("Scope", "Core")]
public sealed class RecordBallotCommandHandlerTests
{
    private readonly VotingStore store = new();

    private Task<bool> Record(RecordBallotCommand request, CancellationToken ct = default) =>
        new RecordBallotCommandHandler(store).Handle(request, ct);

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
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

    [Trait("Type", "B")]
    [Fact]
    public async Task RejectsAtClosingInstant()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Record(new(s, TestData.Membership, s.Options.First().VotingOptionId, s.ClosesAt)));
        Assert.Empty(store.Ballots);
        Assert.False(store.Participation[0].HasVoted);
    }
}
