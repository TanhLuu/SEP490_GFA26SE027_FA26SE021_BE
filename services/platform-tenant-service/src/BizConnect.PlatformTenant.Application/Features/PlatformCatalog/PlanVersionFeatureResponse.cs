using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PlanVersionFeatureResponse(Guid FeatureId, string Code, string Name, CatalogStatus Status);
