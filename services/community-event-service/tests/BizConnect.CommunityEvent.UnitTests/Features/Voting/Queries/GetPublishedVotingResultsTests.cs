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

}
