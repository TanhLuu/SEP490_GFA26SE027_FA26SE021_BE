using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;
public sealed class UploadVerificationDocumentCommandHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries) : IRequestHandler<UploadVerificationDocumentCommand, CompanyVerificationDocumentView>
{
    public async Task<CompanyVerificationDocumentView> Handle(UploadVerificationDocumentCommand request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        return CompanyVerificationDocumentView.From(r);
    }

    private async Task<CompanyVerificationDocument> HandleCoreAsync(UploadVerificationDocumentCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        // The first file of a dossier the owner starts opens it: a failed upload leaves neither a case nor a file.
        var starts = request.CaseId is null;
        var caseId = request.CaseId ?? Guid.NewGuid();
        var version = request.Version;
        var documentType = request.Type;
        var fileName = request.Name;
        var contentType = request.ContentType;
        var content = request.Content;
        await actor.OwnerAsync(companyId, ct);
        Rules.Require(!string.IsNullOrWhiteSpace(documentType) && documentType.Length <= 80 && !string.IsNullOrWhiteSpace(fileName) && fileName.Length <= 255 && !fileName.Any(char.IsControl), 400, "INVALID_DOCUMENT_METADATA");
        var type = await DocumentTypeCatalogActions.RequireActiveAsync(store, documentType, ct);
        if (starts)
            await RequireStartAsync(companyId, type, ct);
        var target = starts ? null : await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId && x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        // Into a dossier the owner opened, any optional type can be added.
        Rules.Require(target is null || target.Kind == VerificationCaseKind.CHANGE_REQUEST || target.RequestedDocumentTypes.Contains(documentType) || !type.IsRequired && await actions.SelfSubmittedAsync(target, ct), 409, "DOCUMENT_TYPE_NOT_REQUESTED");
        var stored = await storage.PutAsync(CompanyVerificationActions.StorageKind, caseId, content, contentType, ct);
        try
        {
            return await store.SerializedAsync(companyId, async () =>
            {
                if (starts)
                    version = await StartAsync(companyId, caseId, type, ct);
                var(item, company) = await actions.LoadOwnedAsync(companyId, caseId, version, ct);
                Rules.Require(item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "VERIFICATION_CASE_NOT_EDITABLE");
                if (!starts && await actions.SelfSubmittedAsync(item, ct))
                {
                    await actions.RequireSelfSubmissionAsync(company, ct);
                    if (!item.RequestedDocumentTypes.Contains(documentType))
                    {
                        Rules.Require(item.RequestedDocumentTypes.Length < CompanyVerificationRules.MaximumRequestedTypes, 409, "VERIFICATION_DOCUMENT_TYPES_LIMIT");
                        item.RequestedDocumentTypes = [.. item.RequestedDocumentTypes, documentType];
                    }
                }

                // Limits count the files currently in the dossier; removing a reviewed file frees its place.
                Rules.Require(await queries.CountAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentType == documentType && x.RemovedAt == null, ct) < DocumentEvidence.MaximumFilesPerType, 409, "DOCUMENT_TYPE_FILE_LIMIT_REACHED");
                Rules.Require(await queries.CountAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.RemovedAt == null, ct) < CompanyVerificationRules.MaximumDocuments, 409, "DOCUMENT_LIMIT_REACHED");
                var now = clock.GetUtcNow();
                if (item.SubmittedAt is { } submitted && now <= submitted)
                    now = submitted.AddTicks(10);
                var document = new CompanyVerificationDocument
                {
                    DocumentId = Guid.NewGuid(),
                    CaseId = caseId,
                    DocumentType = documentType,
                    FileName = Path.GetFileName(fileName.Replace('\\', '/')),
                    ObjectKey = stored.ObjectKey,
                    ContentType = stored.ContentType,
                    ChecksumSha256 = stored.ChecksumSha256,
                    UploadedAt = now
                };
                item.UpdatedAt = now;
                store.Touch(item);
                store.Add(document);
                await store.SaveAsync(ct);
                return document;
            }, ct);
        }
        catch
        {
            await storage.DeleteAsync(CompanyVerificationActions.StorageKind, caseId, stored.ObjectKey, CancellationToken.None);
            throw;
        }
    }

    /// <summary>Only an optional document of a verified, active company that owes no mandatory one, one dossier at a time.</summary>
    private async Task RequireStartAsync(Guid companyId, RegistrationDocumentType type, CancellationToken ct)
    {
        Rules.Require(!type.IsRequired, 409, "DOCUMENT_TYPE_MANDATORY");
        var company = await actions.CompanyAsync(companyId, ct);
        await actions.RequireSelfSubmissionAsync(company, ct);
        Rules.Require(await actions.OpenCaseAsync(companyId, VerificationCaseKind.REVERIFICATION, ct) is null, 409, "VERIFICATION_CASE_ALREADY_OPEN");
    }

    private async Task<long> StartAsync(Guid companyId, Guid caseId, RegistrationDocumentType type, CancellationToken ct)
    {
        // Checked again under the company lock: another device, the platform or the Super Admin may have acted meanwhile.
        await RequireStartAsync(companyId, type, ct);
        var now = clock.GetUtcNow();
        var item = new CompanyVerificationCase
        {
            CaseId = caseId,
            CompanyId = companyId,
            Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.AWAITING_OWNER,
            Severity = VerificationSeverity.NOTICE,
            Reason = StartReason,
            RequestedDocumentTypes = [type.Code],
            DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays),
            OpenedByAccountId = actor.AccountId,
            CreatedAt = now,
            UpdatedAt = now
        };
        store.Add(item);
        actions.AddHistory(item, null, VerificationCaseStatus.AWAITING_OWNER, StartReason, now);
        await store.SaveAsync(ct);
        return item.Version;
    }

    /// <summary>Shown to people only; who opened the case is read from its opener.</summary>
    public const string StartReason = "Doanh nghiệp tự bổ sung giấy tờ không bắt buộc.";
}
