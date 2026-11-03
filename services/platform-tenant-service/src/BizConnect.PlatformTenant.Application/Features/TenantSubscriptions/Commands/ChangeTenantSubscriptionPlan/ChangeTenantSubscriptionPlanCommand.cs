using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ChangeTenantSubscriptionPlan;
public sealed record ChangeTenantSubscriptionPlanCommand(Guid TenantId, Guid TargetPlanVersionId, SubscriptionOperation Operation, bool AcceptRemainingTimeLoss = false) : ICommand<SubscriptionChangeResponse>;
