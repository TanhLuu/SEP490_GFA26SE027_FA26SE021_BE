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

    /// <summary>Joining an event is the member company's own act: association staff roles never take part, whatever
    /// they were granted (they are TENANT-scoped and carry no company anyway).</summary>
    [Theory]
    [InlineData("CUSTOM")]
    [InlineData("ASSOCIATION_ADMIN")]
    public async Task AssociationStaffAreNeverParticipants(string role)
    {
        actor.Role = role;
        actor.Permissions = CommunityPermissions.All.ToHashSet();

        var error = await Assert.ThrowsAsync<ForbiddenException>(() => Resolve());
        Assert.Equal(EventCodes.RoleNotAllowed, error.Code);
    }

    [Fact]
    public async Task WrongTenantDoesNotDiscloseReason() =>
        Assert.Null((await Assert.ThrowsAsync<ForbiddenException>(() => Resolve(Guid.NewGuid()))).Code);
}
