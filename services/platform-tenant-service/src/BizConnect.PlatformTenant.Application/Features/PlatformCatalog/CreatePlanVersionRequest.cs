using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Domain.ValueObjects;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record CreatePlanVersionRequest
{
    public IReadOnlyList<PlanAiModel>? AiModels { get; init; }
    public int VersionNo { get; init; }
    public decimal PriceAmount { get; init; }
    public BillingPeriod? BillingPeriod { get; init; }
    public DateTimeOffset EffectiveFrom { get; init; }
    public DateTimeOffset? EffectiveTo { get; init; }
    public IReadOnlyCollection<CreatePlanVersionFeatureRequest> Features { get; init; } = [];
    public IReadOnlyCollection<CreatePlanVersionQuotaRequest> Quotas { get; init; } = [];
}
