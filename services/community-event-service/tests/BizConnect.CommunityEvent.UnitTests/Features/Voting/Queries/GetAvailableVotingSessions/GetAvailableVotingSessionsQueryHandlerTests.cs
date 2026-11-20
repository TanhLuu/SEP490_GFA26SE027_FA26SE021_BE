using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetAvailableVotingSessions;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetAvailableVotingSessions;

public sealed class GetAvailableVotingSessionsQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public GetAvailableVotingSessionsQueryHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact]
    public async Task ListsSnapshotMemberSessions()
    {
        store.Seed(VotingData.Session(VotingSessionStatus.OPEN));

        var result = await new GetAvailableVotingSessionsQueryHandler(requests, store, clock).Handle(new(TestData.Tenant, new(), "pending"), default);

        Assert.Single(result.Items);
        Assert.Equal(TestData.Membership, store.LastMembership);
    }
}
