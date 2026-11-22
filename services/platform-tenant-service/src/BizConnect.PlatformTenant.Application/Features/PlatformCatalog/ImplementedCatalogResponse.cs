namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record ImplementedCatalogResponse(IReadOnlyList<CatalogCapability> Features, IReadOnlyList<CatalogCapability> Quotas, IReadOnlyList<BillingPeriodOption> BillingPeriods);
