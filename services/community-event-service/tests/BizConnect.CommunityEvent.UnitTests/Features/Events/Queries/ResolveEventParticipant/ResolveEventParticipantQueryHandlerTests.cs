using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Events.Queries.ResolveEventParticipant;

/// <summary>Only eligible company accounts may participate in the requested association.</summary>
[Trait("Scope", "Core")]
public sealed class ResolveEventParticipantQueryHandlerTests
{
    private readonly EventBoundary boundary = new();
    private readonly TestActor actor = new() { Role = "BUSINESS_OWNER" };

    private Task<EventParticipantContext> Resolve(Guid? tenant = null) =>
        new ResolveEventParticipantQueryHandler(actor, boundary).Handle(new(tenant ?? TestData.Tenant), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task BusinessOwnerIsParticipant() => Assert.Equal(TestData.Membership, (await Resolve()).MembershipId);

    [Trait("Type", "A")]
    [Fact]
    public async Task WrongTenantDoesNotDiscloseReason() =>
        Assert.Null((await Assert.ThrowsAsync<ForbiddenException>(() => Resolve(Guid.NewGuid()))).Code);
}
