using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Policies;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
using BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.UploadTenantChangeAttachment;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantChangeRequests.Commands.UploadTenantChangeAttachment;

/// <summary>
/// Limit current attachments to five and validate the request and file before writing storage.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UploadTenantChangeAttachmentCommandHandlerTests
{
    private readonly TenantChangeRequestsWorld _w = new();
    private readonly FakePrivateFiles _files = new();
    private readonly FakeDocumentCatalog _catalog = new();
    private TenantAccessPolicy Access() => new(_w.Actor);
    private TenantOperationalPolicy Gate() => new(_w.Operational);
    public UploadTenantChangeAttachmentCommandHandlerTests() { _w.Actor.Granted.Add(TenantPermissions.ProfileUpdate); _w.Actor.Granted.Add(TenantPermissions.ProfileRead); }

    private Task<TenantChangeAttachmentInfo> Upload(TenantChangeRequest row, byte[]? bytes = null) =>
        new UploadTenantChangeAttachmentCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, _files, _catalog, Gate()).Handle(new(TestData.TenantId, row.RequestId, row.Version, "decision.jpg", "image/jpeg", bytes ?? TestData.SupportImage, "ESTABLISHMENT"), default);

    [Fact]
    public async Task StoresTypedEvidenceAndTouchesDraft()
    {
        var row = _w.Store.Seed();

        var result = await Upload(row);

        Assert.Equal(("ESTABLISHMENT", false, TestData.SupportImage.Length), (result.DocumentTypeCode, result.Submitted, result.Size));
        Assert.Equal((1, 2L, 1), (_files.Puts, row.Version, _w.Store.Saves));
        Assert.Single(_w.Store.Files);
    }

    [Fact]
    public async Task SixthAttachmentIsRejectedBeforeStorage()
    {
        var row = _w.Store.Seed();
        for (var i = 0; i < 5; i++)
            _w.Store.Files.Add(new() { AttachmentId = Guid.NewGuid(), RequestId = row.RequestId });

        await Assert.ThrowsAsync<ConflictException>(() => Upload(row));
        Assert.Equal((0, 0, 5), (_files.Puts, _w.Store.Saves, _w.Store.Files.Count));
    }


    [Fact]
    public async Task AReturnedRequestWithFiveReviewedFilesTakesANewOneAfterRemovingOne()
    {
        var row = _w.Store.Seed();
        row.SubmittedAt = TestData.Now.AddDays(-1);
        for (var i = 0; i < 5; i++)
            _w.Store.Files.Add(new() { AttachmentId = Guid.NewGuid(), RequestId = row.RequestId, CreatedAt = row.SubmittedAt.Value });

        await Assert.ThrowsAsync<ConflictException>(() => Upload(row));
        _w.Store.Files[0].RemovedAt = TestData.Now;
        await Upload(row);

        Assert.Equal((6, 5), (_w.Store.Files.Count, _w.Store.Files.Count(f => f.RemovedAt is null)));
    }

    [Fact]
    public async Task FileTooSmallThrowsValidationException()
    {
        var row = _w.Store.Seed();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Upload(row, new byte[1]));
    }

    [Fact]
    public async Task NonExistentRequestThrowsNotFound()
    {
        var handler = new UploadTenantChangeAttachmentCommandHandler(_w.Store, Access(), _w.Actor, _w.Clock, _files, _catalog, Gate());
        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.Handle(new(TestData.TenantId, Guid.NewGuid(), 1, "decision.jpg", "image/jpeg", TestData.SupportImage, "ESTABLISHMENT"), default));
    }

}
