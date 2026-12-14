using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument;
public sealed class MemberViewDocumentQueryHandler(MemberProfileActions actions, ICompanyDataStore store, IDocumentStorage storage) : IRequestHandler<MemberViewDocumentQuery, DocumentDownload>
{
    public async Task<DocumentDownload> Handle(MemberViewDocumentQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var id = request.id;
        var documentId = request.documentId;
        var member = await actions.MemberAsync(tenant, id, ct);
        var registration = await ApprovedBusinessProfile.RequireAsync(store, member.CompanyId, ct);
        var document = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == registration.RegistrationId && x.DocumentId == documentId && x.RemovedAt == null, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        Rules.Require(document.ContentType is "application/pdf" or "image/png" or "image/jpeg", 415, "DOCUMENT_PREVIEW_UNSUPPORTED");
        return await storage.ReadAsync("registration", registration.RegistrationId, document.ObjectKey, document.ChecksumSha256, document.FileName, ct);
    }
}
