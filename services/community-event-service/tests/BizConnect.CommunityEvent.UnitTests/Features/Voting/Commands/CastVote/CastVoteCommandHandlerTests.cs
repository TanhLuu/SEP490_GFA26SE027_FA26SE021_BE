using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CastVote;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.CastVote;

public sealed class CastVoteCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public CastVoteCommandHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact]
    public async Task PassesResolvedMembershipAndOptionToBallotBoundary()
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

    [Fact]
    public Task UnknownSessionIsNotFound() =>
        Assert.ThrowsAsync<BizConnect.CommunityEvent.Application.Common.NotFoundException>(() => new CastVoteCommandHandler(requests, clock, unit, store).Handle(new(TestData.Tenant, Guid.NewGuid(), new(Guid.NewGuid())), default));

    [Fact]
    public Task EmptySessionGuidIsNotFound() =>
        Assert.ThrowsAsync<BizConnect.CommunityEvent.Application.Common.NotFoundException>(() => new CastVoteCommandHandler(requests, clock, unit, store).Handle(new(TestData.Tenant, Guid.Empty, new(Guid.NewGuid())), default));
}
