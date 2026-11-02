using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Commands.SetWorkspaceImage;
public sealed class SetWorkspaceImageCommandHandler(ITenantWorkspaceStore store, ITenantOperationalGate gate, TimeProvider clock) : IRequestHandler<SetWorkspaceImageCommand, (TenantBranding Branding, string? PreviousKey)>
{
    public Task<(TenantBranding Branding, string? PreviousKey)> Handle(SetWorkspaceImageCommand r, CancellationToken cancellationToken)
    {
        var tenantId = r.TenantId;
        var favicon = r.Favicon;
        var key = r.Key;
        var contentType = r.ContentType;
        var checksum = r.Checksum;
        var size = r.Size;
        var actorId = r.Actor;
        var now = r.Now;
        var expectedUpdatedAt = r.Expected;
        return store.InLockAsync<(TenantBranding Branding, string? PreviousKey)>(tenantId, async () =>
        {
            await gate.EnsureAsync(tenantId, clock.GetUtcNow(), cancellationToken);
            var tenant = WorkspacePersistenceRules.Required(await store.ReadAsync(tenantId, true, cancellationToken), tenantId, true);
            var branding = tenant.Branding;
            if (expectedUpdatedAt is null || (branding is null ? expectedUpdatedAt != DateTimeOffset.MinValue : branding.UpdatedAt != expectedUpdatedAt.Value.ToUniversalTime()))
                throw new ConflictException("Nhận diện hiệp hội đã thay đổi. Vui lòng tải lại trước khi lưu.", "BRANDING_VERSION_CONFLICT");
            if (branding is null)
            {
                branding = TenantBranding.Create(tenantId, null, null, null, null, now);
                store.Add(branding);
            }

            var previous = favicon ? branding.FaviconObjectKey : branding.LogoObjectKey;
            branding.SetImage(favicon, key, contentType, checksum, size, now);
            Record(tenantId, favicon ? "FAVICON" : "LOGO", previous, key, actorId, now);
            await store.SaveAsync(cancellationToken);
            return (branding, previous);
        }, cancellationToken);
    }

    private void Record(Guid tenantId, string field, string? oldValue, string? newValue, Guid actorId, DateTimeOffset at)
    {
        if (oldValue == newValue)
            return;
        if (WorkspacePersistenceRules.Change(tenantId, field, oldValue, newValue, actorId, at)is { } change)
            store.Add(change);
    }
}
