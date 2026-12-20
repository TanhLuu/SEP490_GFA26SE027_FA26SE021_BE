using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadSupportConversationAttachment;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.UploadSupportConversationAttachment;

/// <summary>
/// An upload to the platform conversation requires platform administrator privileges.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UploadSupportConversationAttachmentCommandHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task PlatformAdminUploadsAttachment()
    {
        var req = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        req.RecipientTenantId = null;
        _w.Store.Requests.Add(req);
        _w.Actor.IsSuperAdmin = true;

        var handler = new UploadSupportConversationAttachmentCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions());
        var res = await handler.Handle(new(null, req.SupportRequestId, "file.jpg", "image/jpeg", TestData.SupportImage), default);

        Assert.NotNull(res);
        Assert.Equal("file.jpg", res.FileName);
    }

    [Fact]
    public async Task NonSuperAdminOnPlatformWorkspaceThrowsForbidden()
    {
        _w.Actor.IsSuperAdmin = false;
        var handler = new UploadSupportConversationAttachmentCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions());

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(null, Guid.NewGuid(), "file.jpg", "image/jpeg", TestData.SupportImage), default));
    }
}
