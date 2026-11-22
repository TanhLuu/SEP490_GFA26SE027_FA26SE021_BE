using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.SearchFinanceTenants;

public sealed class SearchFinanceTenantsQueryHandler(ITenantStore store) : IRequestHandler<SearchFinanceTenantsQuery, IReadOnlyList<Guid>>
{
    public Task<IReadOnlyList<Guid>> Handle(SearchFinanceTenantsQuery query, CancellationToken ct)
    {
        var term = query.Search?.Trim();
        if (string.IsNullOrEmpty(term) || term.Length > 100 || term.Any(char.IsControl))
            throw new ApplicationValidationException("Search must contain between 1 and 100 printable characters.");
        return store.SearchIdsAsync(term, ct);
    }
}
