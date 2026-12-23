using BizConnect.PlatformTenant.Domain.Enums;


namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
public sealed record PlanConfigurationRequest(decimal PriceAmount, BillingPeriod BillingPeriod, IReadOnlyCollection<PlanConfigurationFeatureRequest> Features, Guid? ExpectedPlanVersionId = null);
