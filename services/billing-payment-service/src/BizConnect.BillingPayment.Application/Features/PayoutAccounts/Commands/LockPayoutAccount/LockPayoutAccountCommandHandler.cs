using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.PayoutAccounts.Commands.LockPayoutAccount;
/// <summary>
/// Lock: the receiving account stops at once; checkouts already opened keep their account. Unlock: the same account
/// receives again, unless a newer approved account has replaced it meanwhile. The association's admins are told either way.
/// </summary>
public sealed class LockPayoutAccountCommandHandler(PayoutAccountActions access, IPayoutAccountStore store, TimeProvider clock) : IRequestHandler<LockPayoutAccountCommand, PayoutAccountView>
{
    public async Task<PayoutAccountView> Handle(LockPayoutAccountCommand request, CancellationToken ct)
    {
        access.Authorize(null);
        var target = await store.FindAsync(request.PayoutAccountId, ct);
        BillingActor.Require(target is { TenantId: not null }, 404, "PAYOUT_ACCOUNT_NOT_FOUND");
        var tenant = target!.TenantId;
        return PayoutAccountActions.View(await store.InScopeTransactionAsync(tenant, async () =>
        {
            var active = await store.ActiveAsync(tenant, ct);
            var now = clock.GetUtcNow();
            if (request.Lock)
            {
                BillingActor.Require(active?.PayoutAccountId == request.PayoutAccountId, 409, "PAYOUT_ACCOUNT_NOT_RECEIVING");
                BillingActor.Require(active!.Version == request.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
                active.Status = ActiveStatus.INACTIVE;
                (active.LockedBy, active.LockedAt) = (access.ActorId, now);
                active.UpdatedAt = now;
                active.Version = Guid.NewGuid();
                store.AddEvent(PayoutAccountEvents.Changed(active, PayoutAccountEvents.Locked, now));
                await store.SaveAsync(ct);
                return active;
            }
            // Only the locked account itself, while nothing else receives for the association.
            var locked = (await store.ListAsync(tenant, PayoutReviewStatus.APPROVED, 50, ct)).FirstOrDefault(a => a.PayoutAccountId == request.PayoutAccountId);
            BillingActor.Require(locked is { LockedAt: not null } && locked.CredentialCiphertext.Length > 0, 409, "PAYOUT_ACCOUNT_NOT_LOCKED");
            BillingActor.Require(active is null, 409, "PAYOUT_ACCOUNT_REPLACED");
            var row = await store.TrackedAsync(request.PayoutAccountId, ct) ?? throw new BillingException(404, "PAYOUT_ACCOUNT_NOT_FOUND");
            BillingActor.Require(row.Version == request.ExpectedVersion, 409, "MERCHANT_CONFIGURATION_CHANGED");
            row.Status = ActiveStatus.ACTIVE;
            (row.LockedBy, row.LockedAt, row.UnlockedBy, row.UnlockedAt) = (null, null, access.ActorId, now);
            row.UpdatedAt = now;
            row.Version = Guid.NewGuid();
            store.AddEvent(PayoutAccountEvents.Changed(row, PayoutAccountEvents.Unlocked, now));
            await store.SaveAsync(ct);
            return row;
        }, ct));
    }
}
