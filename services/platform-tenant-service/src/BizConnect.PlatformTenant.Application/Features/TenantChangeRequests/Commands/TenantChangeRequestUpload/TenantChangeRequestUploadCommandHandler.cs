using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.TenantChangeRequestUpload;
public sealed class TenantChangeRequestUploadCommandHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog, ITenantOperationalGate operational) : IRequestHandler<TenantChangeRequestUploadCommand, TenantChangeAttachmentInfo>
{
    public async Task<TenantChangeAttachmentInfo> Handle(TenantChangeRequestUploadCommand message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        Guid requestId = message.requestId;
        long version = message.version;
        string name = message.name;
        string mediaType = message.mediaType;
        byte[] content = message.content;
        CancellationToken ct = token;
        string? documentType = message.documentType;
        Association(tenantId, write: true);
        ValidateFile(name, mediaType, content);
        // Evidence names the document type it proves, from the types the Super Admin shows to associations.
        if (string.IsNullOrWhiteSpace(documentType))
            throw new ApplicationValidationException("Choose the document type of this file.", "DOCUMENT_TYPE_REQUIRED");
        var type = (await catalog.ListAsync(ct)).SingleOrDefault(x => x.Code == documentType) ?? throw new ConflictException("This document type is not accepted for associations.", "DOCUMENT_TYPE_NOT_ACTIVE");
        var attachment = new TenantChangeAttachment
        {
            AttachmentId = Guid.NewGuid(),
            RequestId = requestId,
            UploadedByAccountId = Actor,
            DocumentTypeCode = type.Code,
            DocumentTypeName = type.Name,
            FileName = Path.GetFileName(name.Replace('\\', '/')),
            ContentType = mediaType,
            CreatedAt = clock.GetUtcNow()
        };
        await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, version);
            Require(request.Status == AWAITING_TENANT, "CHANGE_REQUEST_NOT_EDITABLE");
            Require(await unit.AttachmentCountAsync(requestId) < MaximumAttachments, "ATTACHMENT_LIMIT_REACHED");
            var stored = await storage.PutAsync("tenant-change", requestId, attachment.AttachmentId, content, ct);
            attachment.ObjectKey = stored.ObjectKey;
            attachment.ChecksumSha256 = stored.ChecksumSha256;
            attachment.Size = stored.Size;
            unit.Add(attachment);
            Touch(request);
            return request;
        }, ct);
        return new(attachment.AttachmentId, attachment.FileName, attachment.ContentType, content.Length, attachment.CreatedAt, false, attachment.DocumentTypeCode, attachment.DocumentTypeName);
    }

    private const int MaximumAttachments = 5, MaximumAttachmentBytes = 5 * 1024 * 1024;
    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    // ---------- Association ----------
    private async Task<IReadOnlyList<TenantChangeRequestView>> ListAsync(Guid tenantId, CancellationToken ct)
    {
        Association(tenantId, write: false);
        var current = await repository.CurrentAsync(tenantId, tenant => TenantChangeReadRules.Current(tenantId, tenant), ct);
        var views = new List<TenantChangeRequestView>();
        foreach (var request in (await repository.ListAsync(tenantId, null, ct)).Take(50))
            views.Add(new(request, current, await repository.AttachmentsAsync(request, ct)));
        return views;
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
