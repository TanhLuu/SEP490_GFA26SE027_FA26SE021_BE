using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList;
public sealed class IndustryListQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, MediatR.ISender mediator, BizConnect.Caching.IReadCache? cache = null) : IndustryCatalogContext(store, actor, clock, queries, mediator, cache), IRequestHandler<IndustryListQuery, MembershipPage<Industry>>
{
    public async Task<MembershipPage<Industry>> Handle(IndustryListQuery request, CancellationToken ct)
    {
        var search = request.search;
        var status = request.status;
        var page = request.page;
        var pageSize = request.pageSize;
        await actor.SuperAdminAsync(ct);
        Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        var term = search?.Trim().ToLowerInvariant() ?? "";
        Task<MembershipPage<Industry>> Source(CancellationToken token) => queries.PageAsync<Industry>(x => (status == null || x.Status == status) && (term == "" || x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term)), x => x.IndustryId, page, pageSize, token);
        return cache is null ? await Source(ct) : await cache.ReadAsync("platform", "industries", new { term, status, page, pageSize }, 120, Source, ct);
    }
}
