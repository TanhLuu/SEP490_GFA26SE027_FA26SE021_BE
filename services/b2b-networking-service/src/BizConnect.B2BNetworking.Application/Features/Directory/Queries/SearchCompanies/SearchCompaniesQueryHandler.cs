using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;

public sealed class SearchCompaniesQueryHandler(ICurrentActor actor, ICompanyDirectoryStore repository)
    : IRequestHandler<SearchCompaniesQuery, PagedResult<CompanyView>>
{
    public async Task<PagedResult<CompanyView>> Handle(SearchCompaniesQuery request, CancellationToken cancellationToken)
    {
        _ = new Pagination(request.Page, request.PageSize).Offset;
        if (request.Keyword?.Length > 200 ||
            request.IndustryId == Guid.Empty)
            throw new RequestFailure(400, "INVALID_SEARCH_FILTER");
        var access = await new DirectoryAuthorization(actor, repository).AuthorizeAsync(request.TenantId, cancellationToken);
        return await repository.SearchAsync(request, access, cancellationToken);
    }
}
