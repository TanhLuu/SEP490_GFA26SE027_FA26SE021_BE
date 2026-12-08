using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.OpenVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.OpenVotingSession;

public sealed class OpenVotingSessionCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public OpenVotingSessionCommandHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Open(OpenVotingSessionCommand request, CancellationToken ct = default) =>
        new OpenVotingSessionCommandHandler(store, boundary, clock, access, boundary, unit).Handle(request, ct);

    [Fact]
    public async Task SnapshotsDistinctEligibleMembers()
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

    [Fact]
    public async Task DisabledVotingCannotOpen()
    {
        var s = VotingData.Session();
        store.Seed(s, false);
        boundary.Enabled = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Open(new(TestData.Tenant, s.VotingSessionId, new())));
        Assert.Empty(store.Eligibility);
    }

    [Fact]
    public Task UnknownSessionIsNotFound() =>
        Assert.ThrowsAsync<NotFoundException>(() => Open(new(TestData.Tenant, Guid.NewGuid(), new())));
}
