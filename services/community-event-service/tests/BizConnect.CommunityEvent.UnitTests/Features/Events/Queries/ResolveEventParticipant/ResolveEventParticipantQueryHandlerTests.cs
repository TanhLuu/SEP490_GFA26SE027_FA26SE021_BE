using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.ResolveEventParticipant;

public sealed class ResolveEventParticipantQueryHandlerTests
{
    private readonly EventBoundary boundary = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };

    private Task<EventParticipantContext> Resolve(Guid? tenant = null) =>
        new ResolveEventParticipantQueryHandler(actor, boundary).Handle(new(tenant ?? TestData.Tenant), default);

    [Fact]
    public async Task BusinessOwnerIsParticipant() => Assert.Equal(TestData.Membership, (await Resolve()).MembershipId);

    [Fact]
    public async Task CustomRoleNeedsRegisterPermission()
    {
        actor.Role = "CUSTOM";
        await Assert.ThrowsAsync<ForbiddenException>(() => Resolve());

        actor.Permissions = new HashSet<string> { CommunityPermissions.EVENT_REGISTER };
        Assert.Equal(TestData.Company, (await Resolve()).CompanyId);
    }

    [Fact]
    public Task OtherAssociationIsRefused() => Assert.ThrowsAsync<ForbiddenException>(() => Resolve(Guid.NewGuid()));

    [Fact]
    public Task SuspendedCompanyIsRefused()
    {
        boundary.Participant = boundary.Participant with { CompanyUsable = false };
        return Assert.ThrowsAsync<ForbiddenException>(() => Resolve());
    }

    [Fact]
    public Task ActiveMembershipWithoutIdIsInconsistent()
    {
        boundary.Participant = boundary.Participant with { MembershipId = null, MembershipActive = true };
        return Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => Resolve());
    }

    [Fact]
    public Task AnswerForAnotherCompanyIsDiscarded()
    {
        boundary.Participant = boundary.Participant with { CompanyId = Guid.NewGuid() };
        return Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => Resolve());
    }

    [Fact]
    public Task AnonymousVisitorIsUnauthenticated()
    {
        actor.IsAuthenticated = false;
        return Assert.ThrowsAsync<UnauthenticatedException>(() => Resolve());
    }
}
