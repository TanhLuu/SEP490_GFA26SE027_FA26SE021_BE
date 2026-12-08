using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CreateVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.CreateVotingSession;

public sealed class CreateVotingSessionCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public CreateVotingSessionCommandHandlerTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Create(CreateVotingSessionCommand request, CancellationToken ct = default) =>
        new CreateVotingSessionCommandHandler(store, actor, clock, access, boundary).Handle(request, ct);

    [Fact]
    public async Task CreatesDraft()
    {
        var result = await Create(new(TestData.Tenant, VotingData.Request()));

        Assert.Equal(VotingSessionStatus.DRAFT, result.Status);
        Assert.Equal(2, result.Options.Count);
        Assert.Single(store.Sessions);
        Assert.Equal(1, store.Saves);
    }

    [Fact]
    public Task MissingPermissionIsForbidden()
    {
        access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(() => Create(new(TestData.Tenant, VotingData.Request())));
    }

    [Fact]
    public Task BlankTitleIsRejectedAtBoundary() =>
        Assert.ThrowsAnyAsync<Exception>(() => Create(new(TestData.Tenant, VotingData.Request() with { Title = "   " })));
}
