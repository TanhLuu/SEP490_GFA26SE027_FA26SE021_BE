using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.GetVotingSession;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.GetVotingSession;

public sealed class GetVotingSessionQueryHandlerTests
{
    private readonly VotingStore store = new();
    private readonly VotingBoundary boundary = new();
    private readonly TestAccess access = new();

    private Task<VotingDto> Get(Guid id) => new GetVotingSessionQueryHandler(store, access, boundary).Handle(new(TestData.Tenant, id), default);

    [Fact]
    public async Task HistoryStaysReadableWhenVotingIsDisabled()
    {
        var session = VotingData.Session(VotingSessionStatus.CLOSED);
        store.Seed(session);
        boundary.Enabled = false;

        var view = await Get(session.VotingSessionId);

        Assert.Equal((session.VotingSessionId, VotingSessionStatus.CLOSED), (view.VotingSessionId, view.Status));
        Assert.Equal(CommunityPermissions.VOTING_READ, Assert.Single(access.Calls).Permission);
    }

    [Fact]
    public Task UnknownSessionIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Get(Guid.NewGuid()));

    [Fact]
    public Task MemberWithoutReadPermissionIsRefused()
    {
        access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(() => Get(Guid.NewGuid()));
    }
}
