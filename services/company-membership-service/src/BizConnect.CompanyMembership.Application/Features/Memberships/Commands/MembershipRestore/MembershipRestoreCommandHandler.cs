using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;
public sealed class MembershipRestoreCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipLifecycleContext(store, actor, clock, quota, deferred, queries, memberships, mediator), IRequestHandler<MembershipRestoreCommand, Membership>
{
    public async Task<Membership> Handle(MembershipRestoreCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var id = request.id;
        var input = request.input;
        await actor.AssociationAsync(tenant, ct);
        return await store.SerializedAsync(tenant, async () =>
        {
            var member = await LockedAsync(tenant, id, input, ct);
            Rules.Require(member.Status == MembershipStatus.SUSPENDED, 409, "INVALID_MEMBERSHIP_TRANSITION");
            // Money that arrived during the suspension is not an open payment: its term starts with the restore.
            var received = await deferred.Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Queries.BillingStatusPaidPending.BillingStatusPaidPendingQuery(member), ct);
            await NoPendingPaymentAsync(id, ct, received.Select(x => x.SubscriptionId).ToArray());
            var now = clock.GetUtcNow();
            var paid = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.BillingInvoiceId != null && x.StartsAt <= now && x.EndsAt > now, ct);
            Rules.Require(member.EndsAt <= now || member.EndsAt is null || paid.Count > 0 || received.Count > 0, 409, "PAID_MEMBERSHIP_TERM_REQUIRED");
            // Unfreezing an expired term permits buying again, never grants unpaid access.
            var target = member.EndsAt > now && paid.Count > 0 ? MembershipStatus.ACTIVE : member.StartsAt is null ? MembershipStatus.PENDING_FEE : MembershipStatus.EXPIRED;
            if (target is MembershipStatus.ACTIVE or MembershipStatus.PENDING_FEE || received.Count > 0)
                await quota.Send(new BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.QuotaEnsureAvailable.QuotaEnsureAvailableQuery(tenant), ct);
            var restored = await ApplyAsync(member, target, "RESTORED", null, ct);
            if (await deferred.Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferredForMembership.BillingStatusActivateDeferredForMembershipCommand(restored, received), ct) > 0)
                await store.SaveAsync(ct);
            return restored;
        }, ct);
    }
}
