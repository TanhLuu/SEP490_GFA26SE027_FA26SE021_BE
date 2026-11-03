using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CreateVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-01 Create and manage voting session lifecycle
public sealed class CreateVotingSessionTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };
    private readonly TestRequests requests = new();
    public CreateVotingSessionTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Create(CreateVotingSessionCommand request, CancellationToken ct = default) =>
        new CreateVotingSessionCommandHandler(store, actor, clock, access, boundary).Handle(request, ct);

    [Fact, UnitCase("FN-046-01", "UTCID04", "N", Pre = "Valid stored state", Input = "CreateVotingSession: creates Draft",
        Return = "Creates Draft", Exception = "None")]
    public async Task FN046_01_UTCID04_CreatesDraft()
    {
        var result = await Create(new(TestData.Tenant, VotingData.Request()));

        Assert.Equal(VotingSessionStatus.DRAFT, result.Status);
        Assert.Equal(2, result.Options.Count);
        Assert.Single(store.Sessions);
        Assert.Equal(1, store.Saves);
    }
}
