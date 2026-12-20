using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Voting.Queries.ResolveVotingMembership;

/// <summary>Voting requires a company membership within the requested association.</summary>
[Trait("Scope", "Core")]
public sealed class ResolveVotingMembershipQueryHandlerTests
{
    private readonly VotingBoundary boundary = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };

    private Task<Guid> Resolve(bool historical = false) =>
        new ResolveVotingMembershipQueryHandler(actor, boundary, boundary).Handle(new(TestData.Tenant, historical), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task BusinessOwnerVotesAsMembership() => Assert.Equal(TestData.Membership, await Resolve());

    [Trait("Type", "N")]
    [Fact]
    public async Task HistoricalReadWorksWhenVotingIsDisabled()
    {
        boundary.Enabled = false;

        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Resolve());
        Assert.Equal(VotingCodes.Disabled, error.Code);
        Assert.Equal(TestData.Membership, await Resolve(historical: true));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AnotherAssociationStaysAPlainRefusal()
    {
        actor.TenantId = Guid.NewGuid();

        Assert.Null((await Assert.ThrowsAsync<ForbiddenException>(() => Resolve())).Code);
    }
}
