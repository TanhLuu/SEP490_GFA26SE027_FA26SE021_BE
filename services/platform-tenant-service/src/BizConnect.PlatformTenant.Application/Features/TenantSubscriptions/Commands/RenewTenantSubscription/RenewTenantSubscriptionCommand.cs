using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.RenewTenantSubscription;
public sealed record RenewTenantSubscriptionCommand(Guid TenantId, RenewSubscriptionRequest Request) : ICommand<SubscriptionChangeResponse>;
