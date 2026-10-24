using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Renew;

public sealed record RenewCommand(
    Guid TenantId,
    RenewSubscriptionRequest Request) : ICommand<SubscriptionChangeResponse>;
