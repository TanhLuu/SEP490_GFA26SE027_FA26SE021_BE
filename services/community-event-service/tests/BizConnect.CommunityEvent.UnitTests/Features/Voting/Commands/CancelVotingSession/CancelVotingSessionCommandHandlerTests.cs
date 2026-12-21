using BizConnect.CommunityEvent.Application.Features.Voting.Commands.CancelVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands.CancelVotingSession;

/// <summary>Cancelling a voting session prevents further ballots and records the reason.</summary>
[Trait("Scope", "Core")]
public sealed class CancelVotingSessionCommandHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<VotingDto> Cancel(CancelVotingSessionCommand request, CancellationToken ct = default) =>
        new CancelVotingSessionCommandHandler(clock, access, boundary, unit, store).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task CancellingStillWorksAfterThePackageDropsVoting()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);
        boundary.Enabled = false;

        var result = await Cancel(new(TestData.Tenant, s.VotingSessionId, "Gói đã hết hạn"));

        Assert.Equal((VotingSessionStatus.CANCELLED, VotingPhase.CANCELLED), (result.Status, result.Phase));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AnOpenSessionNeedsAReasonAndVotersAreTold()
    {
        var s = VotingData.Session(VotingSessionStatus.OPEN);
        store.Seed(s);

        await Assert.ThrowsAsync<InputValidationException>(() => Cancel(new(TestData.Tenant, s.VotingSessionId)));
        var result = await Cancel(new(TestData.Tenant, s.VotingSessionId, "Sai nội dung phương án"));

        Assert.Equal((VotingSessionStatus.CANCELLED, "Sai nội dung phương án"), (result.Status, result.CancellationReason));
        var notice = Assert.Single(unit.Messages).Payload;
        Assert.Contains("VOTING_UPDATED", notice);
        Assert.Contains(System.Text.Json.JsonSerializer.Serialize("Sai nội dung phương án").Trim('"'), notice);
    }
}
