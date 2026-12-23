using BizConnect.CompanyMembership.Application.Common;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.SearchFinanceCompanies;

public sealed class SearchFinanceCompaniesQueryHandler(ICompanyDirectoryStore store)
    : IRequestHandler<SearchFinanceCompaniesQuery, IReadOnlyList<Guid>>
{
    private const int MaxMatches = 10_000;

    public async Task<IReadOnlyList<Guid>> Handle(SearchFinanceCompaniesQuery request, CancellationToken ct)
    {
        var term = request.Search?.Trim();
        Rules.Require(!string.IsNullOrEmpty(term) && term.Length <= 100 && !term.Any(char.IsControl), 400, "INVALID_COMPANY_SEARCH");
        var ids = await store.SearchVerifiedCompanyIdsAsync(term!, MaxMatches + 1, ct);
        Rules.Require(ids.Count <= MaxMatches, 400, "COMPANY_SEARCH_TOO_BROAD");
        return ids;
    }
}
