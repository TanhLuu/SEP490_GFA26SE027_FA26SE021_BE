using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.TenantChangeRequestDeleteAttachment;
public sealed class TenantChangeRequestDeleteAttachmentCommandHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, IPrivateFileStorage storage, ITenantOperationalGate operational) : IRequestHandler<TenantChangeRequestDeleteAttachmentCommand>
{
    public async Task Handle(TenantChangeRequestDeleteAttachmentCommand message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        Guid requestId = message.requestId;
        Guid attachmentId = message.attachmentId;
        long version = message.version;
        CancellationToken ct = token;
        Association(tenantId, write: true);
        TenantChangeAttachment? removed = null;
        await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, version);
            Require(request.Status == AWAITING_TENANT, "CHANGE_REQUEST_NOT_EDITABLE");
            var attachment = await unit.AttachmentAsync(requestId, attachmentId) ?? throw new NotFoundException("Attachment was not found.");
            // Evidence already submitted for review stays with the request.
            Require(request.SubmittedAt is null || attachment.CreatedAt > request.SubmittedAt, "ATTACHMENT_ALREADY_SUBMITTED");
            removed = attachment;
            unit.Remove(attachment);
            Touch(request);
            return request;
        }, ct);
        if (removed is not null)
            await storage.DeleteAsync("tenant-change", requestId, removed.ObjectKey, ct);
    }

    private async Task<TenantChangeRequestView> WriteAsync(Guid tenantId, bool requireOperational, Func<ITenantChangeUnit, Task<TenantChangeRequest>> work, CancellationToken ct)
    {
        var request = await repository.WriteAsync(tenantId, () => requireOperational ? operational.EnsureAsync(tenantId, clock.GetUtcNow(), ct) : Task.CompletedTask, unit =>
        {
            if (unit is null)
                throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            if (unit.Profile is null)
                throw new NotFoundException("Tenant profile was not found.");
            return work(unit);
        }, ct);
        return new(request, await repository.CurrentAsync(tenantId, tenant => TenantChangeReadRules.Current(tenantId, tenant), ct), await repository.AttachmentsAsync(request, ct));
    }

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }

    private void Touch(TenantChangeRequest request)
    {
        request.UpdatedAt = clock.GetUtcNow();
        request.Version++;
    }
}
