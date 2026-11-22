using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipants;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetVotingParticipants;

public sealed class GetVotingParticipantsQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetVotingParticipantsQueryHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact]
    public async Task EnrichesCompanyName()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        boundary.Enabled = false;

        var result = await new GetVotingParticipantsQueryHandler(new ParticipantDirectory(), store, access, boundary).Handle(new(TestData.Tenant, s.VotingSessionId, new(), null), default);

        Assert.Equal("Business", Assert.Single(result.Items).CompanyName);
    }
}
