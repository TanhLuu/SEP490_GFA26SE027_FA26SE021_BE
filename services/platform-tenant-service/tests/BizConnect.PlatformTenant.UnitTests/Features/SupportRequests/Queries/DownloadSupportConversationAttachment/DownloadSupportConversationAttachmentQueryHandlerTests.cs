using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadSupportConversationAttachment;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.DownloadSupportConversationAttachment;

/// <summary>
/// Prevent callers without platform privileges from downloading platform conversation evidence.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DownloadSupportConversationAttachmentQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task PlatformAdminDownloadNonExistentThrowsNotFound()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new DownloadSupportConversationAttachmentQueryHandler(_w.Access(), _w.Actor, _w.Actions());

        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new(null, Guid.NewGuid(), Guid.NewGuid()), default));
    }

    [Fact]
    public async Task NonSuperAdminOnPlatformWorkspaceThrowsForbidden()
    {
        _w.Actor.IsSuperAdmin = false;
        var handler = new DownloadSupportConversationAttachmentQueryHandler(_w.Access(), _w.Actor, _w.Actions());

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(null, Guid.NewGuid(), Guid.NewGuid()), default));
    }
}
