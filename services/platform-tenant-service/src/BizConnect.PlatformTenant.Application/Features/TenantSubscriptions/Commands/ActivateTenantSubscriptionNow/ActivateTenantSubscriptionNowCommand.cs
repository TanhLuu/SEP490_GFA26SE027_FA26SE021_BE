using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ActivateTenantSubscriptionNow;
public sealed record ActivateTenantSubscriptionNowCommand(Guid TenantId, Guid SubscriptionId, ActivateSubscriptionNowRequest Request) : ICommand<SubscriptionResponse>;
