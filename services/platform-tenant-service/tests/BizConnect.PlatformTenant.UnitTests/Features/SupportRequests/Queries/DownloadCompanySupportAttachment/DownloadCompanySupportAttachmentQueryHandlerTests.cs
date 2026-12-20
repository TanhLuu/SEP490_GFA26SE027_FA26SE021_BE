using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadCompanySupportAttachment;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.DownloadCompanySupportAttachment;

/// <summary>
/// Reject users who do not own the company and handle missing files.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DownloadCompanySupportAttachmentQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task NonCompanyOwnerThrowsForbidden()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new DownloadCompanySupportAttachmentQueryHandler(_w.Store, _w.Actor, _w.Actions());

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()), default));
    }

    [Fact]
    public async Task NotFoundThrows()
    {
        var companyId = Guid.NewGuid();
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["BUSINESS_OWNER"];
        _w.Actor.CompanyId = companyId;

        var handler = new DownloadCompanySupportAttachmentQueryHandler(_w.Store, _w.Actor, _w.Actions());
        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new(companyId, Guid.NewGuid(), Guid.NewGuid()), default));
    }
}
