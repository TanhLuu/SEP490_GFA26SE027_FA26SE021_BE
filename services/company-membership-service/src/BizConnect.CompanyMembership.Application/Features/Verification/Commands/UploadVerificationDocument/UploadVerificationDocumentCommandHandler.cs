using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.UploadVerificationDocument;
public sealed class UploadVerificationDocumentCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<UploadVerificationDocumentCommand, CompanyVerificationDocument>
{
    public async Task<CompanyVerificationDocument> Handle(UploadVerificationDocumentCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var version = request.Version;
        var documentType = request.Type;
        var fileName = request.Name;
        var contentType = request.ContentType;
        var content = request.Content;
        await actor.OwnerAsync(companyId, ct);
        Rules.Require(!string.IsNullOrWhiteSpace(documentType) && documentType.Length <= 80 && !string.IsNullOrWhiteSpace(fileName) && fileName.Length <= 255 && !fileName.Any(char.IsControl), 400, "INVALID_DOCUMENT_METADATA");
        await DocumentTypeCatalogContext.RequireActiveAsync(store, documentType, ct);
        var target = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId && x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        Rules.Require(target.Kind == VerificationCaseKind.CHANGE_REQUEST || target.RequestedDocumentTypes.Contains(documentType), 409, "DOCUMENT_TYPE_NOT_REQUESTED");
        var stored = await storage.PutAsync(StorageKind, caseId, content, contentType, ct);
        try
        {
            return await store.SerializedAsync(companyId, async () =>
            {
                var(item, _) = await LoadOwnedAsync(companyId, caseId, version, ct);
                Rules.Require(item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "VERIFICATION_CASE_NOT_EDITABLE");
                // Submitted evidence stays in history; each new submission round accepts one file per type.
                Rules.Require(await queries.CountAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentType == documentType && (item.SubmittedAt == null || x.UploadedAt > item.SubmittedAt), ct) == 0, 409, "DOCUMENT_TYPE_ALREADY_UPLOADED");
                Rules.Require(await queries.CountAsync<CompanyVerificationDocument>(x => x.CaseId == caseId, ct) < CompanyVerificationRules.MaximumDocuments, 409, "DOCUMENT_LIMIT_REACHED");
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
            await storage.DeleteAsync(StorageKind, caseId, stored.ObjectKey, CancellationToken.None);
            throw;
        }
    }
}
