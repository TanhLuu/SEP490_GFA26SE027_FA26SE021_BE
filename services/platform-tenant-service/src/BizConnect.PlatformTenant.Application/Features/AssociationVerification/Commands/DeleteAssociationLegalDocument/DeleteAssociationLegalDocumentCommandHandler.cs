using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.DeleteAssociationLegalDocument;
public sealed class DeleteAssociationLegalDocumentCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<DeleteAssociationLegalDocumentCommand, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(DeleteAssociationLegalDocumentCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var documentId = request.documentId;
        var version = request.version;
        AssociationVerificationDocument? removed = null;
        await WriteAsync(tenantId, async (_, now) =>
        {
            var current = await OpenAsync(tenantId, ct) ?? throw new NotFoundException("No legal dossier is open.");
            if (current.Version != version)
                throw Stale();
            if (!current.IsEditable())
                throw Rule("LEGAL_VERIFICATION_NOT_EDITABLE");
            RequireNotExpired(current, now);
            var document = await files.FindAsync(documentId, current.VerificationId, null, true, ct);
            if (document is null || document.RemovedAt is not null)
                throw new NotFoundException("Document was not found.");
            // A file the platform already reviewed leaves the current dossier but stays as evidence of that round.
            if (current.SubmittedAt is { } submitted && document.UploadedAt <= submitted)
                document.RemovedAt = now;
            else
            {
                writer.RemoveDocument(document);
                removed = document;
            }
            // A type the association chose and emptied before sending leaves the dossier with its last file.
            if (current.SubmittedAt is null && current.RequestedDocumentTypes.Length > 1 && await SelfSubmittedAsync(current, ct) && await files.CountCurrentAsync(current.VerificationId, ct, document.DocumentTypeCode) <= 1)
                current.RequestedDocumentTypes = current.RequestedDocumentTypes.Where(x => x != document.DocumentTypeCode).ToArray();
            Touch(current, now);
        }, ct);
        if (removed is not null)
            try
            {
                await storage.DeleteAsync(StorageKind, removed.VerificationId, removed.ObjectKey, ct);
            }
            catch
            {
            }

        return await ReadLegalViewAsync(tenantId, ct);
    }
}
