using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Voting.Commands.UpdateVotingSession;
using BizConnect.CommunityEvent.Application.Features.Voting;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Commands;

// FN-046-01 Create, edit and manage session lifecycle
public sealed class UpdateVotingSessionTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestRequests requests = new();
    public UpdateVotingSessionTests() { requests.Returns(TestData.Membership); requests.Returns(true); }

    private Task<VotingDto> Update(UpdateVotingSessionCommand request, CancellationToken ct = default) =>
        new UpdateVotingSessionCommandHandler(access, boundary, unit, store).Handle(request, ct);

    [Fact, UnitCase("FN-046-01", "UTCID05", "N", Pre = "Voting session DRAFT", Input = "Update title to 'Edited'",
        Return = "Draft title updated; saved once", Exception = "None")]
    public async Task FN046_01_UTCID05_UpdatesDraft()
    {
        var s = VotingData.Session();
        store.Seed(s, false);

        var result = await Update(new(TestData.Tenant, s.VotingSessionId, VotingData.Request()with { Title = "Edited" }));

        Assert.Equal("Edited", result.Title);
        Assert.Equal("Edited", store.Sessions[0].Title);
        Assert.Equal(1, store.Saves);
    }
}
