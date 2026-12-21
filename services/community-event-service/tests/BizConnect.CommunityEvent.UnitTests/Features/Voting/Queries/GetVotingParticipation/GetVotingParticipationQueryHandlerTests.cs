using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipation;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetVotingParticipation;

/// <summary>Only a member on the fixed voter list may view participation details.</summary>
[Trait("Scope", "Core")]
public sealed class GetVotingParticipationQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly TestRequests requests = new();
    public GetVotingParticipationQueryHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingParticipationDto> Read(GetVotingParticipationQuery request, CancellationToken ct = default) =>
        new GetVotingParticipationQueryHandler(requests, store, new TestClock()).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task ReturnsSnapshotParticipation()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        var result = await Read(new(TestData.Tenant, s.VotingSessionId));

        Assert.True(result.Eligible);
        Assert.False(result.HasVoted);
        Assert.Equal(2, result.Options.Count);
        Assert.Equal(VotingResultVisibility.PUBLISHED_AFTER_CLOSE, result.ResultVisibility);
        Assert.Null(result.PublishedAt);
        Assert.Null(result.ClosedAt);
        Assert.Equal(VotingPhase.VOTING, result.Phase);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CompanyOutsideTheVoterListIsToldItIsNotEligible()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s, snapshot: false);

        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, s.VotingSessionId)));

        Assert.Equal(VotingCodes.NotEligible, error.Code);
    }
}
