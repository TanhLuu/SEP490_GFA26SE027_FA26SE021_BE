using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.CancelSubscriptionForAssociation;
/// <summary>The Super Admin cancels an unpaid package purchase the association left open, for example before closing it.</summary>
public sealed record CancelSubscriptionForAssociationCommand(Guid TenantId, Guid SubscriptionId) : IRequest<SubscriptionResponse>;

public sealed class CancelSubscriptionForAssociationCommandHandler(TimeProvider clock, TenantSubscriptionsActions actions) : IRequestHandler<CancelSubscriptionForAssociationCommand, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(CancelSubscriptionForAssociationCommand request, CancellationToken ct) =>
        actions.CancelSubscriptionPurchaseAsync(request.TenantId, request.SubscriptionId, SubscriptionCancellationReasons.CancelledByPlatform, clock.GetUtcNow(), false, ct);
}
