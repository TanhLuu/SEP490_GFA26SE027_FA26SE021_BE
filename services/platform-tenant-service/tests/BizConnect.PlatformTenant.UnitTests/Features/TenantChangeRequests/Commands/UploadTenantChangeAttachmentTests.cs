using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UploadTenantChangeAttachment;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands;

// FN-014-02 Create, edit and submit a change request
public sealed class UploadTenantChangeAttachmentTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private readonly FakePrivateFiles _files = new();
    private readonly FakeDocumentCatalog _catalog = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public UploadTenantChangeAttachmentTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeAttachmentInfo> Upload(TenantChangeRequest row, byte[]? bytes = null) =>
        new UploadTenantChangeAttachmentCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, _files, _catalog, Gate()).Handle(new(TestData.TenantId, row.RequestId, row.Version, "decision.jpg", "image/jpeg", bytes ?? TestData.SupportImage, "ESTABLISHMENT"), default);

    [Fact, UnitCase("FN-014-02", "UTCID05", "N", Pre = "Draft change request at version 1", Input = "Upload an ESTABLISHMENT document",
        Return = "File stored once as unsubmitted evidence; draft version 2", Exception = "None")]
    public async Task FN014_02_UTCID05_StoresTypedEvidenceAndTouchesDraft()
    {
        var row = _w.Store.Seed();

        var result = await Upload(row);

        Assert.Equal(("ESTABLISHMENT", false, TestData.SupportImage.Length), (result.DocumentTypeCode, result.Submitted, result.Size));
        Assert.Equal((1, 2L, 1), (_files.Puts, row.Version, _w.Store.Saves));
        Assert.Single(_w.Store.Files);
    }

    [Fact, UnitCase("FN-014-02", "UTCID17", "B", Pre = "Five attachments exist", Input = "Sixth file",
        Return = "No storage write", Exception = "ConflictException")]
    public async Task FN014_02_UTCID17_SixthAttachmentIsRejectedBeforeStorage()
    {
        var row = _w.Store.Seed();
        for (var i = 0; i < 5; i++)
            _w.Store.Files.Add(new() { AttachmentId = Guid.NewGuid(), RequestId = row.RequestId });

        await Assert.ThrowsAsync<ConflictException>(() => Upload(row));
        Assert.Equal((0, 0, 5), (_files.Puts, _w.Store.Saves, _w.Store.Files.Count));
    }
}
