using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PlatformPlanDetailResponse(Guid PlanId, string Code, string Name, string? Description, CatalogStatus Status, DateTimeOffset CreatedAt, IReadOnlyCollection<PlanVersionResponse> Versions);
