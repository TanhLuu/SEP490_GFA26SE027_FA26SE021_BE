using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Renew;
public sealed record RenewCommand(Guid TenantId, RenewSubscriptionRequest Request) : ICommand<SubscriptionChangeResponse>;
