namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
public sealed record ChangeSubscriptionPlanRequest(Guid TargetPlanVersionId, bool AcceptRemainingTimeLoss = false);
