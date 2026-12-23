using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.SearchFinanceCompanies;

public sealed record SearchFinanceCompaniesQuery(string Search) : IRequest<IReadOnlyList<Guid>>;
