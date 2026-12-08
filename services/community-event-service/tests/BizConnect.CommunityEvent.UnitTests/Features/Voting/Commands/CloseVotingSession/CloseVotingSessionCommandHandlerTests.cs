using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CloseVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.CloseVotingSession;

public sealed class CloseVotingSessionCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public CloseVotingSessionCommandHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Close(CloseVotingSessionCommand request, CancellationToken ct = default) =>
        new CloseVotingSessionCommandHandler(clock, access, boundary, unit, store).Handle(request, ct);

    [Fact]
    public async Task ClosingSharedSessionPublishesAndQueuesOneNotice()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        var result = await Close(new(TestData.Tenant, s.VotingSessionId));

        Assert.Equal(VotingSessionStatus.CLOSED, result.Status);
        Assert.Equal(TestData.Now, result.ClosedAt);
        Assert.Equal(result.ClosedAt, result.PublishedAt);
        Assert.Equal(1, store.Saves);
        await Assert.ThrowsAsync<VotingStateException>(() => Close(new(TestData.Tenant, s.VotingSessionId)));
        Assert.Contains("VOTING_RESULTS_PUBLISHED", Assert.Single(unit.Messages).Payload);
    }

    [Fact]
    public async Task ClosingInternalSessionKeepsResultsPrivate()
    {
        var session = VotingData.Session(VotingSessionStatus.OPEN);
        session.ResultVisibility = VotingResultVisibility.INTERNAL_ONLY;
        store.Seed(session);

        var result = await Close(new(TestData.Tenant, session.VotingSessionId));

        Assert.Equal(TestData.Now, result.ClosedAt);
        Assert.Null(result.PublishedAt);
        Assert.Empty(unit.Messages);
    }

    [Fact]
    public Task UnknownSessionIsNotFound() =>
        Assert.ThrowsAsync<BizConnect.CommunityEvent.Application.Common.NotFoundException>(() => Close(new(TestData.Tenant, Guid.NewGuid())));
}
