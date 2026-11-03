using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
public sealed record RequestedPlanVersionResponse(Guid PlanVersionId, Guid PlanId, string PlanCode, string PlanName, int VersionNo, decimal PriceAmount, BillingPeriod BillingPeriod, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo);
