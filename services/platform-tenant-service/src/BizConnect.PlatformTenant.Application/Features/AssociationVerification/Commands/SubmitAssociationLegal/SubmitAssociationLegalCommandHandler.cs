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

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;
public sealed class SubmitAssociationLegalCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<SubmitAssociationLegalCommand, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(SubmitAssociationLegalCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var version = request.version;
        var types = await catalog.ListAsync(ct);
        await WriteAsync(tenantId, async (_, now) =>
        {
            var current = await OpenAsync(tenantId, ct) ?? throw new NotFoundException("No legal dossier is open.");
            if (current.Version != version)
                throw Stale();
            if (!current.IsEditable)
                throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            var documents = await files.DocumentsAsync([current.VerificationId], ct);
            if (documents.Length == 0)
                throw Rule("LEGAL_DOCUMENTS_REQUIRED");
            var present = documents.Select(x => x.DocumentTypeCode).ToHashSet(StringComparer.Ordinal);
            // An initial dossier needs every type the catalog requires now; a reverification needs what was asked for,
            // sent after the request (or after the last "more information" message).
            var since = current.Status == NEED_MORE_INFO ? (await files.HistoryAsync([current.VerificationId], ct)).Where(x => x.ToStatus == NEED_MORE_INFO).Max(x => (DateTimeOffset? )x.ChangedAt) ?? current.CreatedAt : current.CreatedAt;
            var missing = current.Kind == AssociationVerificationKind.INITIAL ? types.Where(x => x.Required && !present.Contains(x.Code)).Select(x => x.Code).ToArray() : current.RequestedDocumentTypes.Where(code => !documents.Any(d => d.DocumentTypeCode == code && d.UploadedAt >= since)).ToArray();
            if (missing.Length > 0)
                throw new ConflictException("Required documents are missing: " + string.Join(", ", missing), "LEGAL_DOCUMENTS_REQUIRED");
            var from = current.Status;
            current.Status = SUBMITTED;
            current.SubmittedAt = now;
            Touch(current, now);
            History(current, from, SUBMITTED, null, now);
            Notice(current, "SA", now);
        }, ct);
        return await ViewAsync(tenantId, types, ct);
    }
}
