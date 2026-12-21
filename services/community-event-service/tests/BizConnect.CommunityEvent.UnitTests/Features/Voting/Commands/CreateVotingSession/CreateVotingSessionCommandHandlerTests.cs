using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CreateVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.CreateVotingSession;

/// <summary>Creation validates voting choices, decision rules and schedule.</summary>
[Trait("Scope", "Core")]
public sealed class CreateVotingSessionCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };

    private Task<VotingDto> Create(CreateVotingSessionCommand request, CancellationToken ct = default) =>
        new CreateVotingSessionCommandHandler(store, actor, clock, access, boundary).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task CreatesDraft()
    {
        var result = await Create(new(TestData.Tenant, VotingData.Request()));

        Assert.Equal(VotingSessionStatus.DRAFT, result.Status);
        Assert.Equal(2, result.Options.Count);
        Assert.Single(store.Sessions);
        Assert.Equal(1, store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task MissingPermissionIsForbidden()
    {
        access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(() => Create(new(TestData.Tenant, VotingData.Request())));
    }
}
