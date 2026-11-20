using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.ResolveVotingMembership;

public sealed class ResolveVotingMembershipQueryHandlerTests
{
    private readonly VotingBoundary boundary = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };

    private Task<Guid> Resolve(bool historical = false) =>
        new ResolveVotingMembershipQueryHandler(actor, boundary, boundary).Handle(new(TestData.Tenant, historical), default);

    [Fact]
    public async Task BusinessOwnerVotesAsMembership() => Assert.Equal(TestData.Membership, await Resolve());

    [Fact]
    public async Task HistoricalReadWorksWhenVotingIsDisabled()
    {
        boundary.Enabled = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Resolve());
        Assert.Equal(TestData.Membership, await Resolve(historical: true));
    }

    [Fact]
    public Task CompanyWithoutMembershipIsRefused()
    {
        boundary.Identity = null;
        return Assert.ThrowsAsync<ForbiddenException>(() => Resolve());
    }

    [Fact]
    public Task AnswerForAnotherAccountIsDiscarded()
    {
        boundary.Identity = boundary.Identity! with { AccountId = Guid.NewGuid() };
        return Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => Resolve());
    }

    [Fact]
    public Task CustomRoleWithoutCastPermissionIsRefused()
    {
        actor.Role = "CUSTOM";
        return Assert.ThrowsAsync<ForbiddenException>(() => Resolve());
    }

    [Fact]
    public Task AnonymousVisitorIsUnauthenticated()
    {
        actor.IsAuthenticated = false;
        return Assert.ThrowsAsync<UnauthenticatedException>(() => Resolve());
    }
}
