using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument;
public sealed class MemberViewDocumentQueryHandler(ICompanyDataStore store, IBusinessActor actor, ICompanyOwnerLookup owners, IDocumentStorage storage, MediatR.ISender mediator) : MemberProfileContext(store, actor, owners, storage, mediator), IRequestHandler<MemberViewDocumentQuery, DocumentDownload>
{
    public async Task<DocumentDownload> Handle(MemberViewDocumentQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var id = request.id;
        var documentId = request.documentId;
        var member = await MemberAsync(tenant, id, ct);
        var registration = await ApprovedBusinessProfile.RequireAsync(store, member.CompanyId, ct);
        var document = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == registration.RegistrationId && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        Rules.Require(document.ContentType is "application/pdf" or "image/png" or "image/jpeg", 415, "DOCUMENT_PREVIEW_UNSUPPORTED");
        return await storage.ReadAsync("registration", registration.RegistrationId, document.ObjectKey, document.ChecksumSha256, document.FileName, ct);
    }
}
