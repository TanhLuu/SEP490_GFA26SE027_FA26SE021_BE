using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadAssociationSupportAttachment;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.UploadAssociationSupportAttachment;

/// <summary>
/// Use the correct association or platform workspace for support uploads.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UploadAssociationSupportAttachmentCommandHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task UploadsAttachmentForAssociationAdmin()
    {
        var req = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        req.RecipientTenantId = TestData.TenantId;
        _w.Store.Requests.Add(req);

        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.TenantId = TestData.TenantId;
        _w.Actor.Granted.Add(TenantPermissions.SupportRead);
        _w.Actor.Granted.Add(TenantPermissions.SupportCreate);

        var handler = new UploadAssociationSupportAttachmentCommandHandler(_w.Store, _w.Access(), _w.Actor, _w.Clock, _w.Actions());
        var res = await handler.Handle(new(TestData.TenantId, req.SupportRequestId, "file.jpg", "image/jpeg", TestData.SupportImage), default);

        Assert.NotNull(res);
        Assert.Equal("file.jpg", res.FileName);
    }

    [Fact]
    public async Task SuperAdminUsesPlatformWorkspace()
    {
        _w.Actor.IsSuperAdmin = true; // Super admin forbidden on association inbox
        var handler = new UploadAssociationSupportAttachmentCommandHandler(_w.Store, _w.Access(), _w.Actor, _w.Clock, _w.Actions());

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(TestData.TenantId, Guid.NewGuid(), "file.jpg", "image/jpeg", TestData.SupportImage), default));
    }
}
