namespace BizConnect.CompanyMembership.Application.Features.Companies;
/// <summary>What the tax authority holds for a tax ID, for the platform to compare with a declared identity.</summary>
public sealed record TaxRegistryLookup(string TaxId, bool Found, TaxRegistryRecord? Record);
