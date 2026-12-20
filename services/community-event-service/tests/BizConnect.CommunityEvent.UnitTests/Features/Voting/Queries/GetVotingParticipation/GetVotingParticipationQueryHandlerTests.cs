using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipation;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetVotingParticipation;

public sealed class GetVotingParticipationQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly TestRequests requests = new();
    public GetVotingParticipationQueryHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingParticipationDto> Read(GetVotingParticipationQuery request, CancellationToken ct = default) =>
        new GetVotingParticipationQueryHandler(requests, store, new TestClock()).Handle(request, ct);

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

    [Fact]
    public async Task CompanyOutsideTheVoterListIsToldItIsNotEligible()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s, snapshot: false);

        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, s.VotingSessionId)));

        Assert.Equal(VotingCodes.NotEligible, error.Code);
    }

    [Theory]
    [InlineData(VotingResultVisibility.INTERNAL_ONLY, false)]
    [InlineData(VotingResultVisibility.PUBLISHED_AFTER_CLOSE, false)]
    [InlineData(VotingResultVisibility.PUBLISHED_AFTER_CLOSE, true)]
    public async Task ReturnsPublicationStateForClosedSession(VotingResultVisibility visibility, bool published)
    {
        var session = VotingData.Session(VotingSessionStatus.CLOSED);
        session.ResultVisibility = visibility;
        session.PublishedAt = published ? TestData.Now : null;
        store.Seed(session);

        var result = await Read(new(TestData.Tenant, session.VotingSessionId));

        Assert.Equal(visibility, result.ResultVisibility);
        Assert.Equal(session.PublishedAt, result.PublishedAt);
        Assert.Equal(TestData.Now, result.ClosedAt);
        Assert.Equal(TestData.Now.AddHours(1), result.ClosesAt);
        Assert.False(result.HasVoted);
    }
}
