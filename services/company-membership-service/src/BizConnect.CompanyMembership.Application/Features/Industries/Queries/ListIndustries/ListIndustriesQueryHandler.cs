using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;
public sealed class ListIndustriesQueryHandler(IBusinessActor actor, ICompanyDirectoryStore directoryStore) : IRequestHandler<ListIndustriesQuery, IReadOnlyList<IndustryCatalogView>>
{
    public async Task<IReadOnlyList<IndustryCatalogView>> Handle(ListIndustriesQuery request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return r.Select(IndustryCatalogView.From).ToArray();
    }

    private async Task<IReadOnlyList<Industry>> HandleCoreAsync(ListIndustriesQuery request, CancellationToken cancellationToken)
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
