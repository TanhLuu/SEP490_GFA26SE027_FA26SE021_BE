using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public interface IPlanCatalogStore
{
    Task<PlatformPlan?> GetPlanWithVersionsAsync(Guid planId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlatformPlan>> GetActivePlansWithVersionsAsync(CancellationToken cancellationToken);
    Task<PlatformPlan?> GetActivePlanWithVersionsAsync(Guid planId, CancellationToken cancellationToken);
    Task<PlatformPlan?> GetPlanForUpdateAsync(Guid planId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlatformPlan>> GetPlansAsync(CatalogStatus? status, CancellationToken cancellationToken);
    Task<bool> PlanCodeExistsAsync(string code, CancellationToken cancellationToken);
    Task<PlanVersion?> GetPlanVersionWithDetailsAsync(Guid planVersionId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PlanVersion>> VersionsAsync(Guid planId, bool details, CancellationToken ct);
}
