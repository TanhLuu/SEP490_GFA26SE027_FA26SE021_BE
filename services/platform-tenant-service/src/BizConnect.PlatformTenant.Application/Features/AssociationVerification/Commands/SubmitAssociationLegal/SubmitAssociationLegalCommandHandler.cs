using BizConnect.Storage;
using MediatR;
using static BizConnect.PlatformTenant.Application.Features.AssociationVerification.AssociationVerificationRules;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

using static BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.EnforceAssociationDocuments;

namespace BizConnect.PlatformTenant.Application.Features.AssociationVerification.Commands.SubmitAssociationLegal;
public sealed class SubmitAssociationLegalCommandHandler(IAssociationVerificationReader reader, IAssociationVerificationFiles files, IAssociationVerificationWriter writer, ICurrentAccount account, ITenantAccessAuthorizer access, TimeProvider clock, IPrivateFileStorage storage, IAssociationDocumentCatalog catalog) : AssociationVerificationContext(reader, files, writer, account, access, clock, storage, catalog), IRequestHandler<SubmitAssociationLegalCommand, AssociationLegalView>
{
    public async Task<AssociationLegalView> Handle(SubmitAssociationLegalCommand request, CancellationToken ct)
    {
        var tenantId = request.tenantId;
        var types = await catalog.ListAsync(ct);
        await WriteAsync(tenantId, async (tenant, now) =>
        {
            var current = await OpenAsync(tenantId, ct) ?? throw new NotFoundException("No legal dossier is open.");
            RequireSame(current, request.verificationId, request.version);
            if (!current.IsEditable())
                throw Rule("INVALID_LEGAL_VERIFICATION_TRANSITION");
            RequireNotExpired(current, now);
            var self = await SelfSubmittedAsync(current, ct);
            if (self)
                await RequireSelfSubmissionAsync(tenant, types, ct);
            await DeclareTaxIdAsync(tenant, current.Kind, request.taxId, now, ct);
            var documents = await files.DocumentsAsync([current.VerificationId], ct);
            if (documents.Length == 0)
                throw Rule("LEGAL_DOCUMENTS_REQUIRED");
            var present = documents.Select(x => x.DocumentTypeCode).ToHashSet(StringComparer.Ordinal);
            // An initial dossier needs every type the catalog requires now; a required reverification needs every type asked
            // for in the current dossier, and an optional one at least one of them. Files that were already right can stay.
            var missing = current.Kind == AssociationVerificationKind.INITIAL ? types.Where(x => x.Required && !present.Contains(x.Code)).Select(x => x.Code).ToArray() : current.RequestedDocumentTypes.Where(code => !present.Contains(code)).ToArray();
            if (current.Kind == AssociationVerificationKind.REVERIFICATION && current.Severity != AssociationVerificationSeverity.SUSPEND && missing.Length < current.RequestedDocumentTypes.Length)
                missing = [];
            if (missing.Length > 0)
                throw new ConflictException("Required documents are missing: " + string.Join(", ", missing), "LEGAL_DOCUMENTS_REQUIRED");
            // A reverification the platform returned goes back only after the association added, replaced or removed a file.
            if (current.Kind == AssociationVerificationKind.REVERIFICATION && current.Status == NEED_MORE_INFO)
            {
                var returnedAt = (await files.HistoryAsync([current.VerificationId], ct)).Where(x => x.FromStatus == SUBMITTED && x.ToStatus == NEED_MORE_INFO).Max(x => (DateTimeOffset?)x.ChangedAt) ?? current.CreatedAt;
                var everything = await files.DocumentsAsync([current.VerificationId], ct, includeRemoved: true);
                if (!everything.Any(d => d.UploadedAt >= returnedAt || d.RemovedAt >= returnedAt))
                    throw Rule("LEGAL_SUPPLEMENT_REQUIRED");
            }
            // Required documents sent after the deadline are accepted, but the association is suspended until they are approved.
            if (RequiredTypes(current.RequestedDocumentTypes, types).Length > 0 && EnforceAssociationDocumentsCommandHandler.SuspendOverdue(tenant, current, now))
                StatusNotice(tenant, EnforceAssociationDocumentsCommandHandler.SuspensionReason, now);
            var from = current.Status;
            current.Status = SUBMITTED;
            current.SubmittedAt = documents.Select(x => x.UploadedAt).Append(now).Max();
            Touch(current, now);
            History(current, from, SUBMITTED, null, now);
            Notice(current, "SA", now, self);
        }, ct);
        return await ViewAsync(tenantId, types, ct);
    }

    /// <summary>The association declares its own tax ID with its first dossier (checked like a company's and unique
    /// among associations); a reverification keeps the declared one, which changes only through a change request.</summary>
    private async Task DeclareTaxIdAsync(BizConnect.PlatformTenant.Domain.Entities.Tenant tenant, AssociationVerificationKind kind, string? supplied, DateTimeOffset now, CancellationToken ct)
    {
        var taxId = string.IsNullOrWhiteSpace(supplied) ? tenant.TaxId : TenantTaxIdRules.Normalize(supplied);
        if (taxId == tenant.TaxId)
        {
            if (taxId is null)
                throw new ApplicationValidationException("Enter the association's tax ID before sending the dossier.", "TENANT_TAX_ID_REQUIRED");
            return;
        }

        if (kind != AssociationVerificationKind.INITIAL)
            throw Rule("TENANT_TAX_ID_LOCKED");
        TenantTaxIdRules.Issuable(taxId);
        if (await reader.TaxIdTakenAsync(taxId!, tenant.TenantId, ct))
            throw new ConflictException("The tax ID belongs to another association.", "TENANT_TAX_ID_IN_USE");
        tenant.ChangeTaxId(taxId!, now);
    }
}
