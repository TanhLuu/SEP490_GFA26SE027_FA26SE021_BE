using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipRestore;
public sealed class MembershipRestoreCommandHandler(MembershipQuotaGuardActions membershipQuotaGuardActions, BizConnect.CompanyMembership.Application.Features.MembershipBilling.BillingInvoiceStatusHandlerActions billingStatus, MembershipLifecycleActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<MembershipRestoreCommand, MembershipView>
{
    public async Task<MembershipView> Handle(MembershipRestoreCommand request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        return MembershipView.From(r);
    }

    private async Task<Membership> HandleCoreAsync(MembershipRestoreCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var id = request.id;
        var input = request.input;
        await actor.AssociationAsync(tenant, ct);
        return await store.SerializedAsync(tenant, async () =>
        {
            var member = await actions.LockedAsync(tenant, id, input, ct);
            Rules.Require(member.Status == MembershipStatus.SUSPENDED, 409, "INVALID_MEMBERSHIP_TRANSITION");
            // Money that arrived during the suspension is not an open payment: its term starts with the restore.
            var received = await billingStatus.PaidPendingAsync(member, ct);
            await actions.NoPendingPaymentAsync(id, ct, received.Select(x => x.SubscriptionId).ToArray());
            var now = clock.GetUtcNow();
            var paid = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.BillingInvoiceId != null && x.StartsAt <= now && x.EndsAt > now, ct);
            Rules.Require(member.EndsAt <= now || member.EndsAt is null || paid.Count > 0 || received.Count > 0, 409, "PAID_MEMBERSHIP_TERM_REQUIRED");
            // Unfreezing an expired term permits buying again, never grants unpaid access.
            var target = member.EndsAt > now && paid.Count > 0 ? MembershipStatus.ACTIVE : member.StartsAt is null ? MembershipStatus.PENDING_FEE : MembershipStatus.EXPIRED;
            if (target is MembershipStatus.ACTIVE or MembershipStatus.PENDING_FEE || received.Count > 0)
                await membershipQuotaGuardActions.QuotaEnsureAvailableAsync(tenant, ct);
            var restored = await actions.ApplyAsync(member, target, "RESTORED", null, ct);
            if (await billingStatus.BillingStatusActivateDeferredForMembershipAsync(restored, received, ct) > 0)
                await store.SaveAsync(ct);
            return restored;
        }, ct);
    }
}
