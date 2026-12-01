using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetAssociationCompanyNames;

/// <summary>Display names of the companies on an association's invoices, for whoever may read those invoices.</summary>
public sealed record GetAssociationCompanyNamesQuery(Guid TenantId, IReadOnlyList<Guid>? CompanyIds) : IQuery<IReadOnlyList<CompanyName>>;
