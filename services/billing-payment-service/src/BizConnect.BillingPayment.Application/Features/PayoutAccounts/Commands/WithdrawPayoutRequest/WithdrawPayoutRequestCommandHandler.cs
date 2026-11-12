using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.WithdrawPayoutRequest;
public sealed class WithdrawPayoutRequestCommandHandler(PayoutAccountActions access, IPayoutAccountStore store, TimeProvider clock) : IRequestHandler<WithdrawPayoutRequestCommand, PayoutSetupView>
{
    public async Task<PayoutSetupView> Handle(WithdrawPayoutRequestCommand request, CancellationToken ct)
    {
        access.Authorize(request.TenantId);
        return PayoutAccountActions.Setup(await store.InScopeTransactionAsync(request.TenantId, async () =>
        {
            var latest = await store.LatestAsync(request.TenantId, ct);
            BillingActor.Require(latest?.Version == request.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            BillingActor.Require(latest is { ReviewStatus: PayoutReviewStatus.PENDING }, 409, "PAYOUT_REQUEST_NOT_PENDING");
            latest!.ReviewStatus = PayoutReviewStatus.WITHDRAWN;
            latest.UpdatedAt = clock.GetUtcNow();
            latest.Version = Guid.NewGuid();
            await store.SaveAsync(ct);
            return await store.ListAsync(request.TenantId, null, 50, ct);
        }, ct));
    }
}
