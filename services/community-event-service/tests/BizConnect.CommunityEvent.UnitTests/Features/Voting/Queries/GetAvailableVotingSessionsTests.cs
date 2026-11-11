using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetAvailableVotingSessions;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries;

// FN-046-02 Cast a vote and view participation status
public sealed class GetAvailableVotingSessionsTests
{
    private readonly VotingStore store = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetAvailableVotingSessionsTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact, UnitCase("FN-046-02", "UTCID03", "N", Pre = "One OPEN session; member in its snapshot", Input = "Member lists pending voting sessions",
        Return = "Session listed for the resolved membership", Exception = "None")]
    public async Task FN046_02_UTCID03_ListsSnapshotMemberSessions()
    {
        store.Seed(VotingData.Session(VotingSessionStatus.OPEN));

        var result = await new GetAvailableVotingSessionsQueryHandler(requests, store, clock).Handle(new(TestData.Tenant, new(), "pending"), default);

        Assert.Single(result.Items);
        Assert.Equal(TestData.Membership, store.LastMembership);
    }
}
