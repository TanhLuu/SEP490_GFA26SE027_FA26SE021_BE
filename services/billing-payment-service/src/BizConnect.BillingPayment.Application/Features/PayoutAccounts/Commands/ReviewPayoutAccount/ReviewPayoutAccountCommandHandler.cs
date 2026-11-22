using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.ReviewPayoutAccount;
public sealed class ReviewPayoutAccountCommandHandler(PayoutAccountActions access, IPayoutAccountStore store, IMerchantCipher cipher, TimeProvider clock, IWebhookRegistrar webhooks) : IRequestHandler<ReviewPayoutAccountCommand, PayoutAccountView>
{
    public async Task<PayoutAccountView> Handle(ReviewPayoutAccountCommand request, CancellationToken ct)
    {
        access.Authorize(null);
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        BillingActor.Require(request.Approve || reason is { Length: >= 3 }, 400, "REVIEW_REASON_REQUIRED");
        BillingActor.Require(reason is null || reason.Length <= 1000 && !reason.Any(c => char.IsControl(c) && c is not '\n' and not '\r'), 400, "REVIEW_REASON_INVALID");
        var target = await store.FindAsync(request.PayoutAccountId, ct);
        BillingActor.Require(target is { TenantId: not null }, 404, "PAYOUT_ACCOUNT_NOT_FOUND");
        var tenant = target!.TenantId;
        var reviewed = await store.InScopeTransactionAsync(tenant, async () =>
        {
            // Only the newest request can be pending: a newer submission withdraws the older one.
            var latest = await store.LatestAsync(tenant, ct);
            BillingActor.Require(latest?.PayoutAccountId == request.PayoutAccountId && latest.ReviewStatus == PayoutReviewStatus.PENDING, 409, "PAYOUT_REQUEST_NOT_PENDING");
            BillingActor.Require(latest!.Version == request.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            var now = clock.GetUtcNow();
            if (request.Approve && await store.ActiveAsync(tenant, ct) is { } active)
            {
                active.Status = ActiveStatus.INACTIVE;
                active.UpdatedAt = now;
                active.Version = Guid.NewGuid();
                await store.SaveAsync(ct);
            }
            latest.ReviewStatus = request.Approve ? PayoutReviewStatus.APPROVED : PayoutReviewStatus.REJECTED;
            if (request.Approve)
                latest.Status = ActiveStatus.ACTIVE;
            latest.ReviewedBy = access.ActorId;
            latest.ReviewedAt = now;
            latest.ReviewNote = reason;
            latest.UpdatedAt = now;
            latest.Version = Guid.NewGuid();
            store.AddEvent(PayoutAccountEvents.Changed(latest, request.Approve ? PayoutAccountEvents.Approved : PayoutAccountEvents.Rejected, now));
            await store.SaveAsync(ct);
            return latest;
        }, ct);
        // Payments reach the association's webhook from now on; a failed registration is reconciled by polling.
        var webhook = request.Approve ? await webhooks.RegisterAsync(PaymentProvider.PAYOS, reviewed.MerchantId, cipher.Unprotect(reviewed), ct) : null;
        return PayoutAccountActions.View(reviewed) with { WebhookStatus = webhook };
    }
}
