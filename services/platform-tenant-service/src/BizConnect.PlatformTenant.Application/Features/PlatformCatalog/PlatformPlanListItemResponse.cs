using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PlatformPlanListItemResponse(Guid PlanId, string Code, string Name, string? Description, CatalogStatus Status, IReadOnlyCollection<PlanVersionSummaryResponse> Versions);
