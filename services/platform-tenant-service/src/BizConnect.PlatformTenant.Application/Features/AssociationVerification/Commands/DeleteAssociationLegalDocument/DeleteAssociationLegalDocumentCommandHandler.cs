using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using LegalVerificationCase = BizConnect.PlatformTenant.Domain.Entities.AssociationVerification;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification;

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
            if (!current.IsEditable)
                throw Rule("LEGAL_VERIFICATION_NOT_EDITABLE");
            var document = await files.FindAsync(documentId, current.VerificationId, null, true, ct) ?? throw new NotFoundException("Document was not found.");
            // Files the platform has already reviewed stay with the dossier.
            if (current.SubmittedAt is { } submitted && document.UploadedAt <= submitted)
                throw Rule("LEGAL_DOCUMENT_ALREADY_SUBMITTED");
            writer.RemoveDocument(document);
            removed = document;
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
