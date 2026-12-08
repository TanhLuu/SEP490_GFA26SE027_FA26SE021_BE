using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CancelVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.CancelVotingSession;

public sealed class CancelVotingSessionCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public CancelVotingSessionCommandHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Cancel(CancelVotingSessionCommand request, CancellationToken ct = default) =>
        new CancelVotingSessionCommandHandler(access, boundary, unit, store).Handle(request, ct);

    [Fact]
    public async Task PersistsLifecycleChange()
    {
        var s = VotingData.Session(VotingSessionStatus.DRAFT);
        store.Seed(s);

        var result = await Cancel(new(TestData.Tenant, s.VotingSessionId));

        Assert.Equal(VotingSessionStatus.CANCELLED, result.Status);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public async Task RejectsInvalidState()
    {
        var s = VotingData.Session(VotingSessionStatus.CANCELLED);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Cancel(new(TestData.Tenant, s.VotingSessionId)));
        Assert.Equal(0, store.Saves);
        Assert.Empty(unit.Messages);
    }

    [Fact]
    public Task UnknownSessionIsNotFound() =>
        Assert.ThrowsAsync<BizConnect.CommunityEvent.Application.Common.NotFoundException>(() => Cancel(new(TestData.Tenant, Guid.NewGuid())));
}
