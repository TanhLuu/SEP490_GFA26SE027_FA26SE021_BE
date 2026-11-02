using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument;
public sealed class DownloadApprovedBusinessDocumentQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<global::BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument.DownloadApprovedBusinessDocumentQuery, DocumentDownload>
{
    public async Task<DocumentDownload> Handle(global::BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument.DownloadApprovedBusinessDocumentQuery r, CancellationToken ct)
    {
        var id = r.Id;
        var documentId = r.DocumentId;
        var tenantId = r.TenantId;
        var application = tenantId is { } tenant ? await ReviewApplicationAsync(tenant, id, ct) : await OwnerApplicationAsync(id, ct);
        Rules.Require(tenantId is null || application.Status != MembershipApplicationStatus.DRAFT, 403, "JOIN_REQUEST_NOT_SUBMITTED");
        var registration = await ApprovedBusinessProfile.RequireAsync(store, application.CompanyId, ct);
        var document = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == registration.RegistrationId && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync("registration", registration.RegistrationId, document.ObjectKey, document.ChecksumSha256, document.FileName, ct);
    }
}
