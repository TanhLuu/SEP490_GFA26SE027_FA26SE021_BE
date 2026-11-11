using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.PublishVotingResults;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-04 Publish and view published results
public sealed class PublishVotingResultsTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public PublishVotingResultsTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Publish(PublishVotingResultsCommand request, CancellationToken ct = default) =>
        new PublishVotingResultsCommandHandler(clock, access, boundary, unit, store).Handle(request, ct);

    [Fact, UnitCase("FN-046-04", "UTCID01", "N", Pre = "Voting session CLOSED", Input = "Publish results",
        Return = "PublishedAt set; saved once; notice queued", Exception = "None")]
    public async Task FN046_04_UTCID01_PersistsLifecycleChange()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);

        var result = await Publish(new(TestData.Tenant, s.VotingSessionId));

        Assert.Equal(VotingSessionStatus.CLOSED, result.Status);
        Assert.Equal(1, store.Saves);
        Assert.Equal(TestData.Now, result.PublishedAt);
        Assert.Single(unit.Messages);
    }

    [Fact, UnitCase("FN-046-04", "UTCID02", "A", Pre = "Voting session CANCELLED", Input = "Publish results",
        Return = "Nothing saved or queued", Exception = "VotingStateException")]
    public async Task FN046_04_UTCID02_RejectsInvalidState()
    {
        var s = VotingData.Session(VotingSessionStatus.CANCELLED);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Publish(new(TestData.Tenant, s.VotingSessionId)));
        Assert.Equal(0, store.Saves);
        Assert.Empty(unit.Messages);
    }
}
