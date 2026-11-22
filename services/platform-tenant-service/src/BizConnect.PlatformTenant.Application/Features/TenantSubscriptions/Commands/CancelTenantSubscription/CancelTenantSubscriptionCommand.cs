using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelTenantSubscription;
public sealed record CancelTenantSubscriptionCommand(Guid TenantId, Guid SubscriptionId) : ICommand<SubscriptionResponse>;
