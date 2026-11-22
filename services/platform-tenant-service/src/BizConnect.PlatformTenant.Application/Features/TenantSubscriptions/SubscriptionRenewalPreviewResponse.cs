using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed record SubscriptionRenewalPreviewResponse(Guid SubscriptionId, string PlanName, PlanVersionResponse CurrentConfiguration, PlanVersionResponse RenewalConfiguration, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool PriceChanged, bool BenefitsChanged);
