using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipation;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries;

// FN-046-02 Cast a vote and view participation status
public sealed class GetVotingParticipationTests
{
    private readonly VotingStore store = new();
    private readonly TestRequests requests = new();
    public GetVotingParticipationTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingParticipationDto> Read(GetVotingParticipationQuery request, CancellationToken ct = default) =>
        new GetVotingParticipationQueryHandler(requests, store).Handle(request, ct);

    [Fact, UnitCase("FN-046-02", "UTCID05", "N", Pre = "Voting session OPEN; member eligible, not voted", Input = "Member reads own participation",
        Return = "Eligible = true, HasVoted = false, 2 options", Exception = "None")]
    public async Task FN046_02_UTCID05_ReturnsSnapshotParticipation()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        var result = await Read(new(TestData.Tenant, s.VotingSessionId));

        Assert.True(result.Eligible);
        Assert.False(result.HasVoted);
        Assert.Equal(2, result.Options.Count);
    }
}
