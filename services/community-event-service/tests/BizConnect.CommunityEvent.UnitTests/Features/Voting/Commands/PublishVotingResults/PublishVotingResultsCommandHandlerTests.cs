using BizConnect.CommunityEvent.Application.Features.Voting.Commands.PublishVotingResults;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.PublishVotingResults;

public sealed class PublishVotingResultsCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public PublishVotingResultsCommandHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Publish(PublishVotingResultsCommand request, CancellationToken ct = default) =>
        new PublishVotingResultsCommandHandler(clock, access, boundary, unit, store).Handle(request, ct);

    [Fact]
    public async Task ManagerCanPublishPreviouslyClosedUnpublishedSession()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        s.PublishedAt = null;
        store.Seed(s);

        var result = await Publish(new(TestData.Tenant, s.VotingSessionId));

        Assert.Equal(VotingSessionStatus.CLOSED, result.Status);
        Assert.Equal(1, store.Saves);
        Assert.Equal(TestData.Now, result.PublishedAt);
        Assert.Single(unit.Messages);
    }

    [Fact]
    public async Task RejectsInvalidState()
    {
        var s = VotingData.Session(VotingSessionStatus.CANCELLED);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Publish(new(TestData.Tenant, s.VotingSessionId)));
        Assert.Equal(0, store.Saves);
        Assert.Empty(unit.Messages);
    }

    [Fact]
    public Task UnknownSessionIsNotFound() =>
        Assert.ThrowsAsync<BizConnect.CommunityEvent.Application.Common.NotFoundException>(() => Publish(new(TestData.Tenant, Guid.NewGuid())));
}
