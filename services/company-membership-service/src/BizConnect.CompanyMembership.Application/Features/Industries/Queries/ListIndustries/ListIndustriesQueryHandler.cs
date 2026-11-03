using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;
public sealed class ListIndustriesQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyDirectoryStore directoryStore, MediatR.ISender mediator, ICompanyRepresentativeLookup? representatives = null) : CompanyProfileContext(store, actor, clock, directoryStore, mediator, representatives), IRequestHandler<ListIndustriesQuery, IReadOnlyList<Industry>>
{
    public async Task<IReadOnlyList<Industry>> Handle(ListIndustriesQuery request, CancellationToken cancellationToken)
    {
        var search = request.Search;
        var page = request.PageNumber;
        var pageSize = request.PageSize;
        var ct = cancellationToken;
        await actor.ApplicantAsync(ct);
        Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        return await directoryStore.IndustriesAsync(search, page, pageSize, ct);
    }
}
