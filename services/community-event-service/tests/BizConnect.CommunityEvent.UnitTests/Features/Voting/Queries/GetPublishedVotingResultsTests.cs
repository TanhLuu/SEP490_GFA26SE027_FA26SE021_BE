using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetPublishedVotingResults;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries;

// FN-046-04 Publish voting results
public sealed class GetPublishedVotingResultsTests
{
    private readonly VotingStore store = new();
    private readonly TestRequests requests = new();
    public GetPublishedVotingResultsTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingResults> Read(GetPublishedVotingResultsQuery request, CancellationToken ct = default) =>
        new GetPublishedVotingResultsQueryHandler(requests, store, store).Handle(request, ct);

    [Fact, UnitCase("FN-046-04", "UTCID03", "N", Pre = "Valid stored state", Input = "GetPublishedVotingResults: returns Published Results To Snapshot Member",
        Return = "Returns Published Results To Snapshot Member", Exception = "None")]
    public async Task FN046_04_UTCID03_ReturnsPublishedResultsToSnapshotMember()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        VotingSessionRules.Publish(s, TestData.Now);
        store.Seed(s);

        var result = await Read(new(TestData.Tenant, s.VotingSessionId));

        Assert.Equal(s.VotingSessionId, result.VotingSessionId);
        Assert.Equal(1, result.TotalEligible);
        Assert.Equal(1, store.ReadLocks);
    }

    [Fact, UnitCase("FN-046-04", "UTCID04", "A", Pre = "Valid stored state", Input = "GetPublishedVotingResults: hides Unpublished Results",
        Return = "No result; mutation is rejected", Exception = "NotFoundException")]
    public async Task FN046_04_UTCID04_HidesUnpublishedResults()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, s.VotingSessionId)));
    }

    [Fact, UnitCase("FN-046-04", "UTCID05", "A", Pre = "Valid stored state", Input = "GetPublishedVotingResults: rejects Viewer Outside Eligibility Snapshot",
        Return = "No result; mutation is rejected", Exception = "ForbiddenException")]
    public async Task FN046_04_UTCID05_RejectsViewerOutsideEligibilitySnapshot()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        VotingSessionRules.Publish(s, TestData.Now);
        store.Seed(s, false);

        await Assert.ThrowsAsync<ForbiddenException>(() => Read(new(TestData.Tenant, s.VotingSessionId)));
        Assert.Equal(0, store.Saves);
    }
}
