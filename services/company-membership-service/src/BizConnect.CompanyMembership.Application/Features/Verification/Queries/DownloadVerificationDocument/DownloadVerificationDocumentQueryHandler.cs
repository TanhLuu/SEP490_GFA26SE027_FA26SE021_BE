using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.DownloadVerificationDocument;
public sealed class DownloadVerificationDocumentQueryHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, IDocumentStorage storage) : IRequestHandler<DownloadVerificationDocumentQuery, DocumentDownload>
{
    public async Task<DocumentDownload> Handle(DownloadVerificationDocumentQuery request, CancellationToken ct)
    {
        var caseId = request.CaseId;
        var documentId = request.DocumentId;
        var ownerCompanyId = request.OwnerCompanyId;
        if (ownerCompanyId is { } companyId)
            await actor.OwnerAsync(companyId, ct);
        else
            await actor.SuperAdminAsync(ct);
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        Rules.Require(ownerCompanyId is null || item.CompanyId == ownerCompanyId, 404, "VERIFICATION_CASE_NOT_FOUND");
        var document = await store.FindAsync<CompanyVerificationDocument>(x => x.CaseId == caseId && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync(CompanyVerificationActions.StorageKind, caseId, document.ObjectKey, document.ChecksumSha256, document.FileName, ct);
    }
}
