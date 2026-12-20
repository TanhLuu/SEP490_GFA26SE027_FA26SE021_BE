using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadAssociationSupportAttachment;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.DownloadAssociationSupportAttachment;

/// <summary>
/// Resolve evidence in the appropriate workspace and reject missing files.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DownloadAssociationSupportAttachmentQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task SuperAdminUsesPlatformWorkspace()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new DownloadAssociationSupportAttachmentQueryHandler(_w.Store, _w.Access(), _w.Actor, _w.Actions());

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(TestData.TenantId, Guid.NewGuid(), Guid.NewGuid()), default));
    }

    [Fact]
    public async Task NotFoundThrows()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.TenantId = TestData.TenantId;
        _w.Actor.Granted.Add(TenantPermissions.SupportRead);

        var handler = new DownloadAssociationSupportAttachmentQueryHandler(_w.Store, _w.Access(), _w.Actor, _w.Actions());
        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new(TestData.TenantId, Guid.NewGuid(), Guid.NewGuid()), default));
    }
}
