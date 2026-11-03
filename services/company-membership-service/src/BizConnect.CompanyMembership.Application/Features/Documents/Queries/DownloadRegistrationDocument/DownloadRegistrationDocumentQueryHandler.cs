using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument;
public sealed class DownloadRegistrationDocumentQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, ICompanyQueryStore queries, IRegistrationStore registrationStore, MediatR.ISender mediator) : RegistrationContext(store, actor, clock, storage, queries, registrationStore, mediator), IRequestHandler<global::BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument.DownloadRegistrationDocumentQuery, DocumentDownload>
{
    public async Task<DocumentDownload> Handle(global::BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument.DownloadRegistrationDocumentQuery r, CancellationToken ct)
    {
        var id = r.Id;
        var documentId = r.DocumentId;
        var admin = r.Admin;
        await LoadAsync(id, admin, ct);
        var doc = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync("registration", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct);
    }
}
