using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ChangePlan;
public sealed record ChangePlanCommand(Guid TenantId, Guid TargetPlanVersionId, SubscriptionOperation Operation, bool AcceptRemainingTimeLoss = false) : ICommand<SubscriptionChangeResponse>;
