using BizConnect.CompanyMembership.Application.Abstractions.Messaging;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.LookupTaxRegistry;
public sealed record LookupTaxRegistryQuery(string TaxId) : IQuery<TaxRegistryLookup>;
