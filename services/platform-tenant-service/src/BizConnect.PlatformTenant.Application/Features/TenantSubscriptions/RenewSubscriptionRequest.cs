using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RenewSubscriptionRequest(Guid ExpectedPlanVersionId, Guid ExpectedSubscriptionId);
