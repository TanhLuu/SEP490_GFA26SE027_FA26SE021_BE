using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Queries.DownloadTenantChangeAttachment;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Queries.DownloadTenantChangeAttachment;

/// <summary>
/// Read owned evidence with integrity metadata and handle a missing file.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DownloadTenantChangeAttachmentQueryHandlerTests
{
    private readonly FakeChangeRequests _store = new();
    private readonly TestAccount _actor = new() { IsSuperAdmin = false };
    private readonly FakePrivateFiles _files = new();
    private TenantAccessPolicy Access() => new(_actor);
    public DownloadTenantChangeAttachmentQueryHandlerTests() { _actor.Granted.Add(TenantPermissions.ProfileUpdate); _actor.Granted.Add(TenantPermissions.ProfileRead); }
    private async Task<TenantChangeAttachment> File(TenantChangeRequest row)
    {
        var id = Guid.NewGuid(); var stored = await _files.PutAsync("tenant-change", row.RequestId, id, TestData.SupportImage, default);
        var file = new TenantChangeAttachment { AttachmentId = id, RequestId = row.RequestId, FileName = "decision.jpg", ContentType = "image/jpeg", ObjectKey = stored.ObjectKey, ChecksumSha256 = stored.ChecksumSha256, Size = stored.Size, CreatedAt = TestData.Now };
        _store.Files.Add(file); return file;
    }

    private Task<TenantChangeAttachmentFile> Read(TenantChangeRequest row, TenantChangeAttachment file) =>
        new DownloadTenantChangeAttachmentQueryHandler(_store, Access(), _actor, _files).Handle(new(TestData.TenantId, row.RequestId, file.AttachmentId), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ReadsOwnedEvidenceWithIntegrityMetadata()
    {
        var row = _store.Seed();

        var file = await File(row);
        var result = await Read(row, file);

        Assert.Equal(TestData.SupportImage, result.Content);
        Assert.Equal("decision.jpg", result.FileName);
        Assert.Equal(("tenant-change", row.RequestId, file.ObjectKey), Assert.Single(_files.Reads));
    }


    [Trait("Type", "A")]
    [Fact]
    public async Task NonExistentFileThrowsNotFound()
    {
        var row = _store.Seed();
        var handler = new DownloadTenantChangeAttachmentQueryHandler(_store, Access(), _actor, _files);
        await Assert.ThrowsAsync<NotFoundException>(
            () => handler.Handle(new(TestData.TenantId, row.RequestId, Guid.NewGuid()), default));
    }
}
