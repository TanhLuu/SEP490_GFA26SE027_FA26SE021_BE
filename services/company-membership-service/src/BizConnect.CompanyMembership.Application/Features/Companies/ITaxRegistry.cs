namespace BizConnect.CompanyMembership.Application.Features.Companies;
/// <summary>The tax authority's public taxpayer records. Returns null when no taxpayer has the ID; throws 503
/// TAX_REGISTRY_UNAVAILABLE when the registry cannot answer.</summary>
public interface ITaxRegistry
{
    Task<TaxRegistryRecord?> FindAsync(string taxId, CancellationToken ct);
}
