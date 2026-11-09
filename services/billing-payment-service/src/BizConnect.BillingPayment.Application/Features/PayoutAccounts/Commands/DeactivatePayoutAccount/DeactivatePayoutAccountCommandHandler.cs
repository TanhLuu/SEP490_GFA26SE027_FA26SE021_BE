using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
public sealed class DeactivatePayoutAccountCommandHandler(PayoutAccountActions access, IPayoutAccountStore store, TimeProvider clock) : IRequestHandler<DeactivatePayoutAccountCommand, PayoutAccountView>
{
    public async Task<PayoutAccountView> Handle(DeactivatePayoutAccountCommand request, CancellationToken ct)
    {
        access.Authorize(request.TenantId);
        return await store.InScopeTransactionAsync(request.TenantId, async () =>
        {
            var current = await store.LatestAsync(request.TenantId, ct);
            BillingActor.Require(current?.Version == request.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            if (current is not null && current.Status == ActiveStatus.ACTIVE) { current.Status = ActiveStatus.INACTIVE; current.UpdatedAt = clock.GetUtcNow(); current.Version = Guid.NewGuid(); await store.SaveAsync(ct); }
            return PayoutAccountActions.View(current);
        }, ct);
    }
}
