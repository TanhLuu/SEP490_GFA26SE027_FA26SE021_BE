namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record ServiceCapabilityManifest(int SchemaVersion, string ServiceCode, IReadOnlyList<CatalogCapability> Features, IReadOnlyList<CatalogCapability> Quotas);
