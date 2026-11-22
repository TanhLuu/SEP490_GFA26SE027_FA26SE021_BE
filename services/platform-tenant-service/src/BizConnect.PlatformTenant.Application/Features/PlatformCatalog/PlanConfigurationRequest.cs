using BizConnect.PlatformTenant.Domain.Enums;

using BizConnect.PlatformTenant.Domain.ValueObjects;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PlanConfigurationRequest(decimal PriceAmount, BillingPeriod BillingPeriod, DateTimeOffset? EffectiveFrom, DateTimeOffset? EffectiveTo, IReadOnlyCollection<PlanConfigurationFeatureRequest> Features, Guid? ExpectedPlanVersionId = null, IReadOnlyList<PlanAiModel>? AiModels = null);
