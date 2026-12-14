using BizConnect.PlatformTenant.Domain.Enums;


namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PlanVersionResponse(Guid PlanVersionId, Guid PlanId, int VersionNo, decimal PriceAmount, BillingPeriod BillingPeriod, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo, DateTimeOffset CreatedAt, IReadOnlyCollection<PlanVersionFeatureResponse> Features, IReadOnlyCollection<PlanVersionQuotaResponse> Quotas);
