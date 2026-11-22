using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.DeactivatePayoutAccount;
/// <summary>Stops new payments to the association's approved account; a request waiting for review is unaffected.</summary>
public sealed class DeactivatePayoutAccountCommandHandler(PayoutAccountActions access, IPayoutAccountStore store, TimeProvider clock) : IRequestHandler<DeactivatePayoutAccountCommand, PayoutSetupView>
{
    public async Task<PayoutSetupView> Handle(DeactivatePayoutAccountCommand request, CancellationToken ct)
    {
        access.Authorize(request.TenantId);
        return PayoutAccountActions.Setup(await store.InScopeTransactionAsync(request.TenantId, async () =>
        {
            var latest = await store.LatestAsync(request.TenantId, ct);
            BillingActor.Require(latest?.Version == request.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            if (await store.ActiveAsync(request.TenantId, ct) is { } active)
            {
                active.Status = ActiveStatus.INACTIVE;
                active.UpdatedAt = clock.GetUtcNow();
                active.Version = Guid.NewGuid();
                await store.SaveAsync(ct);
            }
            return await store.ListAsync(request.TenantId, null, 50, ct);
        }, ct));
    }
}
