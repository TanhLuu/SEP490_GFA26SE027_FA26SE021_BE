using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.UploadAssociationLegalDocument;
public sealed class UploadAssociationLegalDocumentCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<UploadAssociationLegalDocumentCommand, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(UploadAssociationLegalDocumentCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var version = request.version;
        var documentType = request.documentType;
        var fileName = request.fileName;
        var mediaType = request.mediaType;
        var content = request.content;
        ValidateFile(fileName, mediaType, content);
        var types = await catalog.ListAsync(ct);
        var type = types.SingleOrDefault(x => x.Code == documentType) ?? throw new ConflictException("This document type is not accepted for associations.", "DOCUMENT_TYPE_NOT_ACTIVE");
        var document = new AssociationVerificationDocument
        {
            DocumentId = Guid.NewGuid(),
            DocumentTypeCode = type.Code,
            DocumentTypeName = type.Name,
            FileName = Path.GetFileName(fileName.Replace('\\', '/')),
            ContentType = mediaType,
            UploadedByAccountId = Actor
        };
        StoredPrivateFile? stored = null;
        try
        {
            await WriteAsync(tenantId, async (tenant, now) =>
            {
                var current = await OpenAsync(tenantId, ct);
                if (current is null)
                {
                    // Nothing open: an association that never had an approved dossier starts (or restarts) its initial one.
                    if (version is not (null or 0))
                        throw Stale();
                    if (await IsApprovedAsync(tenantId, ct))
                        throw new ConflictException("No dossier is open; use a change request to update approved documents.", "LEGAL_VERIFICATION_NOT_OPEN");
                    if (tenant.Status is TenantStatus.CLOSING or TenantStatus.CLOSED)
                        throw new ConflictException("A closed association cannot submit documents.", "TENANT_NOT_OPERATIONAL");
                    current = new LegalVerificationCase
                    {
                        VerificationId = Guid.NewGuid(),
                        TenantId = tenantId,
                        Kind = AssociationVerificationKind.INITIAL,
                        Status = DRAFT,
                        CreatedAt = now,
                        UpdatedAt = now,
                        Version = 1
                    };
                    writer.AddCase(current);
                    History(current, null, DRAFT, null, now);
                }
                else
                {
                    if (current.Version != version)
                        throw Stale();
                    if (!current.IsEditable())
                        throw Rule("LEGAL_VERIFICATION_NOT_EDITABLE");
                    RequireNotExpired(current, now);
                    Touch(current, now);
                }

                if (current.Kind == AssociationVerificationKind.REVERIFICATION && !current.RequestedDocumentTypes.Contains(type.Code))
                    throw Rule("DOCUMENT_TYPE_NOT_REQUESTED");
                // Limits count the files currently in the dossier; removing a reviewed file frees its place.
                if (await files.CountCurrentAsync(current.VerificationId, ct) >= MaximumDocuments)
                    throw Rule("LEGAL_DOCUMENT_LIMIT_REACHED");
                if (await files.CountCurrentAsync(current.VerificationId, ct, type.Code) >= MaximumFilesPerType)
                    throw Rule("DOCUMENT_TYPE_FILE_LIMIT_REACHED");
                document.VerificationId = current.VerificationId;
                document.Required = type.Required || current.Severity == AssociationVerificationSeverity.SUSPEND;
                // Keep new evidence strictly after the immutable previous round, including equal clock readings.
                document.UploadedAt = current.SubmittedAt is { } submitted && now <= submitted
                    ? submitted.AddTicks(10) : now;
                stored = await storage.PutAsync(StorageKind, current.VerificationId, document.DocumentId, content, ct);
                document.ObjectKey = stored.ObjectKey;
                document.ChecksumSha256 = stored.ChecksumSha256;
                document.Size = stored.Size;
                writer.AddDocument(document);
            }, ct);
        }
        catch when (stored is not null)
        {
            // The row was not committed: remove the orphaned binary (best effort; the write error is what the caller sees).
            try
            {
                await storage.DeleteAsync(StorageKind, document.VerificationId, stored.ObjectKey, CancellationToken.None);
            }
            catch
            {
            }

            throw;
        }

        return await ViewAsync(tenantId, types, ct);
    }
}
