using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.OpenVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-01 Create, edit and manage session lifecycle
public sealed class OpenVotingSessionTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public OpenVotingSessionTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Open(OpenVotingSessionCommand request, CancellationToken ct = default) =>
        new OpenVotingSessionCommandHandler(store, boundary, clock, access, boundary, unit).Handle(request, ct);

    [Fact, UnitCase("FN-046-01", "UTCID04", "N", Pre = "Voting session DRAFT; directory returns the same membership twice", Input = "Open the session",
        Return = "Session OPEN; one eligibility row (deduplicated); opening notice queued", Exception = "None")]
    public async Task FN046_01_UTCID04_SnapshotsDistinctEligibleMembers()
    {
        var s = VotingData.Session();
        store.Seed(s, false);
        boundary.Members = [TestData.Membership, TestData.Membership];

        var result = await Open(new(TestData.Tenant, s.VotingSessionId, new()));

        Assert.Equal(VotingSessionStatus.OPEN, result.Status);
        Assert.Single(store.Eligibility);
        Assert.False(Assert.Single(store.Participation).HasVoted);
        Assert.Single(unit.Messages);
    }
}
