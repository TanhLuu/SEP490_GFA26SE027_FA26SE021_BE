using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAssociationSupportMessages;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetAssociationSupportMessages;

/// <summary>
/// Read support conversations only with support permission in the receiving association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetAssociationSupportMessagesQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsMessagesForAssociationAdmin()
    {
        var req = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        req.RecipientTenantId = TestData.TenantId;
        _w.Store.Requests.Add(req);

        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.TenantId = TestData.TenantId;
        _w.Actor.Granted.Add(TenantPermissions.SupportRead);

        var handler = new GetAssociationSupportMessagesQueryHandler(_w.Store, _w.Store, _w.Access(), _w.Actor);
        var res = await handler.Handle(new(TestData.TenantId, req.SupportRequestId, 1, 10), default);

        Assert.NotNull(res);
    }

    [Fact]
    public async Task SuperAdminUsesPlatformWorkspace()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new GetAssociationSupportMessagesQueryHandler(_w.Store, _w.Store, _w.Access(), _w.Actor);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(TestData.TenantId, Guid.NewGuid(), 1, 10), default));
    }

    [Fact]
    public async Task SupportPermissionDoesNotExposeAnotherAssociationsConversation()
    {
        var otherTenant = Guid.NewGuid();
        var request = SupportRequestRules.Create(otherTenant, Guid.NewGuid(), "Private", "Other association", TestData.Now);
        request.RecipientTenantId = otherTenant;
        _w.Store.Requests.Add(request);
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.TenantId = TestData.TenantId;
        _w.Actor.Granted.Add(TenantPermissions.SupportRead);
        var handler = new GetAssociationSupportMessagesQueryHandler(_w.Store, _w.Store, _w.Access(), _w.Actor);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.Handle(new(TestData.TenantId, request.SupportRequestId, 1, 10), default));

        // Only the scoped request lookup should run, never the message query.
        Assert.Equal(1, _w.Store.Reads);
    }

    [Fact]
    public async Task StaffWithoutSupportPermissionCannotReadTheInbox()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["STAFF"];
        var handler = new GetAssociationSupportMessagesQueryHandler(_w.Store, _w.Store, _w.Access(), _w.Actor);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            handler.Handle(new(TestData.TenantId, Guid.NewGuid(), 1, 10), default));
        Assert.Equal(0, _w.Store.Reads);
    }
}
