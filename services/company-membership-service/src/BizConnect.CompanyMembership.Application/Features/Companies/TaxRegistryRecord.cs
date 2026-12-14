namespace BizConnect.CompanyMembership.Application.Features.Companies;
/// <summary>A taxpayer as the tax authority publishes it; <paramref name="UpdatedAt"/> is when the source last synchronised.</summary>
public sealed record TaxRegistryRecord(string TaxId, string Name, string? InternationalName, string? ShortName, string? Address, string? Status, DateTimeOffset? UpdatedAt);
