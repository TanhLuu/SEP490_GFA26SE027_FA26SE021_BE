using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PlanVersionSummaryResponse(Guid PlanVersionId, int VersionNo, decimal PriceAmount, BillingPeriod BillingPeriod, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo);
