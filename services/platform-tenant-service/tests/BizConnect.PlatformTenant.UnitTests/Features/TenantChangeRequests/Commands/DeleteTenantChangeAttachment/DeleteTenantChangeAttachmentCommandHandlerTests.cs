using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.DeleteTenantChangeAttachment;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.DeleteTenantChangeAttachment;

/// <summary>
/// Preserve reviewed evidence when removing a file and reject stale changes.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeleteTenantChangeAttachmentCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private readonly FakePrivateFiles _files = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public DeleteTenantChangeAttachmentCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }
    private async Task<TenantChangeAttachment> File(TenantChangeRequest row)
    {
        var id = Guid.NewGuid(); var stored = await _files.PutAsync("tenant-change", row.RequestId, id, TestData.SupportImage, default);
        var file = new TenantChangeAttachment { AttachmentId = id, RequestId = row.RequestId, FileName = "decision.jpg", ContentType = "image/jpeg", ObjectKey = stored.ObjectKey, ChecksumSha256 = stored.ChecksumSha256, Size = stored.Size, CreatedAt = TestData.Now };
        _w.Store.Files.Add(file); return file;
    }

    private Task Delete(TenantChangeRequest row, TenantChangeAttachment file) =>
        new DeleteTenantChangeAttachmentCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, _files, Gate()).Handle(new(TestData.TenantId, row.RequestId, file.AttachmentId, row.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task DeletesDraftFileAndStoredObject()
    {
        var row = _w.Store.Seed();

        var file = await File(row);
        await Delete(row, file);

        Assert.Empty(_w.Store.Files);
        Assert.Contains(file.ObjectKey, _files.Deleted);
        Assert.Equal((2L, 1), (row.Version, _w.Store.Saves));
    }


    [Trait("Type", "N")]
    [Fact]
    public async Task AReviewedFileLeavesTheRequestButStaysAsEvidence()
    {
        var row = _w.Store.Seed();
        var file = await File(row);
        row.SubmittedAt = file.CreatedAt;

        await Delete(row, file);

        Assert.Equal(_w.Clock.GetUtcNow(), Assert.Single(_w.Store.Files).RemovedAt);
        Assert.Empty(_files.Deleted);
        await Assert.ThrowsAnyAsync<Exception>(() => Delete(row, _w.Store.Files[0]));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionThrowsConflict()
    {
        var row = _w.Store.Seed();
        var file = await File(row);
        await Assert.ThrowsAsync<ConflictException>(() =>
            new DeleteTenantChangeAttachmentCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, _files, Gate()).Handle(new(TestData.TenantId, row.RequestId, file.AttachmentId, row.Version - 1), default));
    }
}
