using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Reconcile;

public sealed record ReconcileCommand(Guid TenantId, Guid SubscriptionId) : IRequest<SubscriptionResponse>;
public sealed class ReconcileCommandHandler(SubscriptionService service) : IRequestHandler<ReconcileCommand, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(ReconcileCommand request, CancellationToken ct) => service.ReconcileAsync(request.TenantId, request.SubscriptionId, ct);
}
