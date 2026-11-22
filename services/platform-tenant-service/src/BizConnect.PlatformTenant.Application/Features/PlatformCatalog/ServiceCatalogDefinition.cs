namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record ServiceCatalogDefinition(IReadOnlyList<CatalogCapability> Features, IReadOnlyList<CatalogCapability> Quotas);
