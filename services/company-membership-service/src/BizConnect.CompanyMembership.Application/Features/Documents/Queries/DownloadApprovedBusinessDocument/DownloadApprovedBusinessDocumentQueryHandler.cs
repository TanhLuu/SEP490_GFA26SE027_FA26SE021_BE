using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument;
public sealed class DownloadApprovedBusinessDocumentQueryHandler(MembershipApplicationActions actions, ICompanyDataStore store, IDocumentStorage storage) : IRequestHandler<DownloadApprovedBusinessDocumentQuery, DocumentDownload>
{
    public async Task<DocumentDownload> Handle(DownloadApprovedBusinessDocumentQuery r, CancellationToken ct)
    {
        var id = r.Id;
        var documentId = r.DocumentId;
        var tenantId = r.TenantId;
        var application = tenantId is { } tenant ? await actions.ReviewApplicationAsync(tenant, id, ct) : await actions.OwnerApplicationAsync(id, ct);
        Rules.Require(tenantId is null || application.Status != MembershipApplicationStatus.DRAFT, 403, "JOIN_REQUEST_NOT_SUBMITTED");
        // A withdrawn request no longer shares the company dossier with the association.
        Rules.Require(tenantId is null || application.Status != MembershipApplicationStatus.WITHDRAWN, 403, "JOIN_REQUEST_WITHDRAWN");
        var registration = await ApprovedBusinessProfile.RequireAsync(store, application.CompanyId, ct);
        var document = await store.FindAsync<BusinessRegistrationDocument>(x => x.RegistrationId == registration.RegistrationId && x.DocumentId == documentId, ct) ?? throw new BusinessException(404, "DOCUMENT_NOT_FOUND");
        return await storage.ReadAsync("registration", registration.RegistrationId, document.ObjectKey, document.ChecksumSha256, document.FileName, ct);
    }
}
