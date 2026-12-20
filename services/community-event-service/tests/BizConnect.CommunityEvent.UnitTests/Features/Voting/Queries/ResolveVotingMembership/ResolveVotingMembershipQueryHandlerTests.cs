using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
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

        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Resolve());
        Assert.Equal(VotingCodes.Disabled, error.Code);
        Assert.Equal(TestData.Membership, await Resolve(historical: true));
    }

    [Theory]
    [InlineData("ASSOCIATION_ADMIN")]
    [InlineData("CUSTOM")]
    public async Task AssociationStaffAreToldTheirRoleCannotVote(string role)
    {
        actor.Role = role;

        Assert.Equal(VotingCodes.RoleNotAllowed, (await Assert.ThrowsAsync<ForbiddenException>(() => Resolve())).Code);
    }

    [Fact]
    public async Task CompanyWithoutMembershipIsToldSo()
    {
        boundary.Identity = null;

        Assert.Equal(VotingCodes.MembershipRequired, (await Assert.ThrowsAsync<ForbiddenException>(() => Resolve())).Code);
    }

    [Fact]
    public async Task AnotherAssociationStaysAPlainRefusal()
    {
        actor.TenantId = Guid.NewGuid();

        Assert.Null((await Assert.ThrowsAsync<ForbiddenException>(() => Resolve())).Code);
    }
}
