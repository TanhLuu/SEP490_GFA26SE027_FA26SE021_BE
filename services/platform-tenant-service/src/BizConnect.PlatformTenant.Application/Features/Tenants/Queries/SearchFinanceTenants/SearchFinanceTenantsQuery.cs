using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Queries.SearchFinanceTenants;

public sealed record SearchFinanceTenantsQuery(string Search) : IRequest<IReadOnlyList<Guid>>;
