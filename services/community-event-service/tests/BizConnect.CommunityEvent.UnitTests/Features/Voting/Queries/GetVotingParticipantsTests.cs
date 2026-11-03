using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingParticipants;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries;

// FN-046-02 Cast vote and view participation status
public sealed class GetVotingParticipantsTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public GetVotingParticipantsTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    [Fact, UnitCase("FN-046-02", "UTCID06", "N", Pre = "Valid stored state", Input = "GetVotingParticipants: enriches Company Name",
        Return = "Enriches Company Name", Exception = "None")]
    public async Task FN046_02_UTCID06_EnrichesCompanyName()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        boundary.Enabled = false;

        var result = await new GetVotingParticipantsQueryHandler(new ParticipantDirectory(), store, access, boundary).Handle(new(TestData.Tenant, s.VotingSessionId, new(), null), default);

        Assert.Equal("Business", Assert.Single(result.Items).CompanyName);
    }
}
