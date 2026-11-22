using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetPublishedVotingResults;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetPublishedVotingResults;

public sealed class GetPublishedVotingResultsQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly TestRequests requests = new();

    public GetPublishedVotingResultsQueryHandlerTests() => requests.Returns(TestData.Membership);

    private VotingSession Closed(bool published = true, bool snapshot = true)
    {
        var session = VotingData.Session(VotingSessionStatus.CLOSED);
        if (published) session.PublishedAt = TestData.Now;
        store.Seed(session, snapshot);
        return session;
    }

    private Task<VotingResults> Read(Guid session) =>
        new GetPublishedVotingResultsQueryHandler(requests, store, store).Handle(new(TestData.Tenant, session), default);

    [Fact]
    public async Task EligibleMemberSeesPublishedResults()
    {
        var session = Closed();
        store.Result = new(1, new Dictionary<Guid, long> { [session.Options.First().VotingOptionId] = 1 });

        var results = await Read(session.VotingSessionId);

        Assert.Equal((1L, 1L), (results.TotalEligible, results.TotalVotesCast));
        Assert.Equal(new ResolveVotingMembershipQuery(TestData.Tenant, true), Assert.Single(requests.Calls));
        Assert.Equal(1, store.ReadLocks);
    }

    [Fact]
    public Task UnpublishedResultsAreNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Read(Closed(published: false).VotingSessionId));

    [Fact]
    public Task MemberNotEligibleIsRefused() => Assert.ThrowsAsync<ForbiddenException>(() => Read(Closed(snapshot: false).VotingSessionId));

    [Fact]
    public Task UnknownSessionIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Read(Guid.NewGuid()));
}
