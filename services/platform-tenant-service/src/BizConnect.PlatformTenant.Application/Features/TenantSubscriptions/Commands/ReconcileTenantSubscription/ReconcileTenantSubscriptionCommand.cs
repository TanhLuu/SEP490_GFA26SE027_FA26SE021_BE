using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ReconcileTenantSubscription;
public sealed record ReconcileTenantSubscriptionCommand(Guid TenantId, Guid SubscriptionId) : IRequest<SubscriptionResponse>;
