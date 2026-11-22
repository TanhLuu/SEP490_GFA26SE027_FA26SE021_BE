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
        new GetVotingParticipationQueryHandler(requests, store).Handle(request, ct);

    [Fact]
    public async Task ReturnsSnapshotParticipation()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        var result = await Read(new(TestData.Tenant, s.VotingSessionId));

        Assert.True(result.Eligible);
        Assert.False(result.HasVoted);
        Assert.Equal(2, result.Options.Count);
    }
}
