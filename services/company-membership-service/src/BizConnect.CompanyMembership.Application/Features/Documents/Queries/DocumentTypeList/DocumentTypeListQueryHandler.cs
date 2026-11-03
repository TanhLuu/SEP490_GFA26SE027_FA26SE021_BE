using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DocumentTypeList;
public sealed class DocumentTypeListQueryHandler(ICompanyDataStore store, IBusinessActor actor, ICompanyQueryStore queries, MediatR.ISender mediator, BizConnect.Caching.IReadCache? cache = null) : DocumentTypeCatalogContext(store, actor, queries, mediator, cache), IRequestHandler<DocumentTypeListQuery, MembershipPage<RegistrationDocumentType>>
{
    public async Task<MembershipPage<RegistrationDocumentType>> Handle(DocumentTypeListQuery request, CancellationToken ct)
    {
        var search = request.search;
        var status = request.status;
        var page = request.page;
        var size = request.size;
        var audience = request.audience;
        await actor.SuperAdminAsync(ct);
        Rules.Page(page, size);
        Rules.Require(search is null || search.Length <= 200, 400, "INVALID_SEARCH");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        Rules.Require(audience is null or "BUSINESS" or "ASSOCIATION", 400, "INVALID_DOCUMENT_AUDIENCE");
        var term = search?.Trim().ToLowerInvariant() ?? "";
        bool business = audience == "BUSINESS", association = audience == "ASSOCIATION";
        Task<MembershipPage<RegistrationDocumentType>> Source(CancellationToken token) => queries.PageAsync<RegistrationDocumentType>(x => (status == null || x.Status == status) && (!business || x.ForBusiness) && (!association || x.ForAssociation) && (term == "" || x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term)), x => x.DocumentTypeId, page, size, token);
        return cache is null ? await Source(ct) : await cache.ReadAsync("platform", "document-types", new { term, status, audience, page, size }, 120, Source, ct);
    }
}
