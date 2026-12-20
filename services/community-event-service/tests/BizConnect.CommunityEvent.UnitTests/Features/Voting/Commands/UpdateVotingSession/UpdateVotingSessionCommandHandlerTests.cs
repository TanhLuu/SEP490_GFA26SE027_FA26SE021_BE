using BizConnect.CommunityEvent.Application.Features.Voting.Commands.UpdateVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.UpdateVotingSession;

public sealed class UpdateVotingSessionCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public UpdateVotingSessionCommandHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Update(UpdateVotingSessionCommand request, CancellationToken ct = default) =>
        new UpdateVotingSessionCommandHandler(access, boundary, unit, store, new TestClock()).Handle(request, ct);

    [Fact]
    public async Task UpdatesDraft()
    {
        var s = VotingData.Session();
        store.Seed(s, false);

        var result = await Update(new(TestData.Tenant, s.VotingSessionId, VotingData.Request()with { Title = "Edited" }));

        Assert.Equal("Edited", result.Title);
        Assert.Equal("Edited", store.Sessions[0].Title);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public Task UnknownSessionIsNotFound() =>
        Assert.ThrowsAsync<BizConnect.CommunityEvent.Application.Common.NotFoundException>(() => Update(new(TestData.Tenant, Guid.NewGuid(), VotingData.Request())));

    [Fact]
    public Task ClosedSessionCannotBeUpdated()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        return Assert.ThrowsAsync<VotingStateException>(() => Update(new(TestData.Tenant, s.VotingSessionId, VotingData.Request())));
    }
}
