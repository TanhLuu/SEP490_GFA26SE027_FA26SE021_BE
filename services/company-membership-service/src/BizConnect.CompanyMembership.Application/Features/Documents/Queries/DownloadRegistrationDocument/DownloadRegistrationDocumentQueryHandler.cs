using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument;
public sealed class DownloadRegistrationDocumentQueryHandler(RegistrationActions actions, ICompanyDataStore store, IDocumentStorage storage) : IRequestHandler<DownloadRegistrationDocumentQuery, DocumentDownload>
{
    public async Task<DocumentDownload> Handle(DownloadRegistrationDocumentQuery r, CancellationToken ct)
    {
        var id = r.Id;
        var documentId = r.DocumentId;
        var admin = r.Admin;
        await actions.LoadAsync(id, admin, ct);
        var doc = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.DocumentId == documentId && (admin || x.RemovedAt == null), ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync("registration", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct);
    }
}
