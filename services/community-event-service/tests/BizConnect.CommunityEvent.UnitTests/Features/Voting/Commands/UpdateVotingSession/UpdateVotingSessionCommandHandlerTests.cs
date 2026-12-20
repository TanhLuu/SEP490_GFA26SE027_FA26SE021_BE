using BizConnect.CommunityEvent.Application.Features.Voting.Commands.UpdateVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.UpdateVotingSession;

/// <summary>Changes must respect the voting session state and version.</summary>
[Trait("Scope", "Core")]
public sealed class UpdateVotingSessionCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task<VotingDto> Update(UpdateVotingSessionCommand request, CancellationToken ct = default) =>
        new UpdateVotingSessionCommandHandler(access, boundary, unit, store, new TestClock()).Handle(request, ct);

    [Trait("Type", "N")]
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

    [Trait("Type", "A")]
    [Fact]
    public Task ClosedSessionCannotBeUpdated()
    {
        var s = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(s);
        return Assert.ThrowsAsync<VotingStateException>(() => Update(new(TestData.Tenant, s.VotingSessionId, VotingData.Request())));
    }
}
