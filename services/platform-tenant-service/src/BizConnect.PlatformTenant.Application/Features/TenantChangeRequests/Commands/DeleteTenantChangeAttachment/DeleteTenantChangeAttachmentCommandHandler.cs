using BizConnect.Storage;
using MediatR;

using BizConnect.PlatformTenant.Domain.Entities;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.DeleteTenantChangeAttachment;
public sealed class DeleteTenantChangeAttachmentCommandHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, IPrivateFileStorage storage, ITenantOperationalGate operational) : IRequestHandler<DeleteTenantChangeAttachmentCommand>
{
    public async Task Handle(DeleteTenantChangeAttachmentCommand message, CancellationToken ct)
    {
        Guid tenantId = message.tenantId;
        Guid requestId = message.requestId;
        Guid attachmentId = message.attachmentId;
        long version = message.version;
        Association(tenantId, write: true);
        TenantChangeAttachment? removed = null;
        await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, version);
            Require(request.Status == AWAITING_TENANT, "CHANGE_REQUEST_NOT_EDITABLE");
            var attachment = await unit.AttachmentAsync(requestId, attachmentId);
            if (attachment is null || attachment.RemovedAt is not null)
                throw new NotFoundException("Attachment was not found.");
            // A file the platform already reviewed leaves the request but stays as evidence of that round.
            if (request.SubmittedAt is { } submitted && attachment.CreatedAt <= submitted)
                attachment.RemovedAt = clock.GetUtcNow();
            else
            {
                removed = attachment;
                unit.Remove(attachment);
            }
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
