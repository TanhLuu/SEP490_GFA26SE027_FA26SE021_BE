using BizConnect.CompanyMembership.Application.Abstractions.Messaging;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;

public sealed record CompanyName(Guid CompanyId, string DisplayName);
public sealed record GetCompanyNamesQuery(IReadOnlyList<Guid>? CompanyIds) : IQuery<IReadOnlyList<CompanyName>>;
