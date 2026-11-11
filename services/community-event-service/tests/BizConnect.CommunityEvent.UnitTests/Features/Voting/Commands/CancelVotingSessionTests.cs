using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CancelVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-01 Create, edit and manage session lifecycle
public sealed class CancelVotingSessionTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public CancelVotingSessionTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Cancel(CancelVotingSessionCommand request, CancellationToken ct = default) =>
        new CancelVotingSessionCommandHandler(access, boundary, unit, store).Handle(request, ct);

    [Fact, UnitCase("FN-046-01", "UTCID01", "N", Pre = "Voting session DRAFT", Input = "Cancel the session",
        Return = "Session CANCELLED; saved once", Exception = "None")]
    public async Task FN046_01_UTCID01_PersistsLifecycleChange()
    {
        var s = VotingData.Session(VotingSessionStatus.DRAFT);
        store.Seed(s);

        var result = await Cancel(new(TestData.Tenant, s.VotingSessionId));

        Assert.Equal(VotingSessionStatus.CANCELLED, result.Status);
        Assert.Equal(1, store.Saves);
    }

    [Fact, UnitCase("FN-046-01", "UTCID07", "A", Pre = "Voting session already CANCELLED", Input = "Cancel it again",
        Return = "Nothing saved or queued", Exception = "VotingStateException")]
    public async Task FN046_01_UTCID07_RejectsInvalidState()
    {
        var s = VotingData.Session(VotingSessionStatus.CANCELLED);
        store.Seed(s);

        await Assert.ThrowsAsync<VotingStateException>(() => Cancel(new(TestData.Tenant, s.VotingSessionId)));
        Assert.Equal(0, store.Saves);
        Assert.Empty(unit.Messages);
    }
}
