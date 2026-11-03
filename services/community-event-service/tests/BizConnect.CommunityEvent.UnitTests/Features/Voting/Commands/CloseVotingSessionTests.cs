using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CloseVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-01 Create and manage voting session lifecycle
public sealed class CloseVotingSessionTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestRequests requests = new();
    public CloseVotingSessionTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Close(CloseVotingSessionCommand request, CancellationToken ct = default) =>
        new CloseVotingSessionCommandHandler(clock, access, boundary, unit, store).Handle(request, ct);

    [Fact, UnitCase("FN-046-01", "UTCID03", "N", Pre = "Valid stored state", Input = "CloseVotingSession: persists Lifecycle Change",
        Return = "Persists Lifecycle Change", Exception = "None")]
    public async Task FN046_01_UTCID03_PersistsLifecycleChange()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        var result = await Close(new(TestData.Tenant, s.VotingSessionId));

        Assert.Equal(VotingSessionStatus.CLOSED, result.Status);
        Assert.Equal(1, store.Saves);
    }
}
