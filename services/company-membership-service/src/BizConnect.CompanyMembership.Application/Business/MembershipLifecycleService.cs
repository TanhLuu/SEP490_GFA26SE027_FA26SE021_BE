using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipLeaveInput : VersionCommand
{
    public bool CancelPendingPurchase { get; init; }
}

/// <summary>
/// The business leaves an association (H3). A pending purchase blocks leaving unless the owner asks to cancel it: each
/// one is cancelled through Billing (PayOS-verified, refused once money was collected) before the membership ends.
/// </summary>
public sealed class MembershipLeaveService(ICompanyStore store, MembershipLifecycleService lifecycle, MembershipPackageService packages)
{
    public async Task<Membership> LeaveAsync(Guid company, Guid id, MembershipLeaveInput input, CancellationToken ct)
    {
        var member = await lifecycle.OwnerGetAsync(company, id, ct);
        Rules.Version(member.Version, input.Version);
        var version = member.Version;
        if (input.CancelPendingPurchase)
        {
            var pending = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PENDING, ct);
            foreach (var term in pending) await packages.CancelAsync(company, id, term.SubscriptionId, ct);
            // The cancellation itself advanced the version the owner confirmed.
            if (pending.Count > 0) version = (await lifecycle.OwnerGetAsync(company, id, ct)).Version;
        }
        return await lifecycle.LeaveAsync(company, id, new VersionCommand { Version = version }, ct);
    }
}

public sealed class MembershipLifecycleService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, MembershipQuotaGuard quota,
    BillingInvoiceStatusHandler deferred)
{
    public async Task<MembershipPage<Membership>> ListAsync(Guid tenant, MembershipStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        return await store.PageAsync<Membership>(x => x.TenantId == tenant && (status == null || x.Status == status), x => x.MembershipId, page, size, ct);
    }
    public async Task<Membership> OwnerGetAsync(Guid company, Guid id, CancellationToken ct)
    {
        await actor.OwnerAsync(company, ct);
        return await store.FindAsync<Membership>(x => x.CompanyId == company && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
    public async Task<MembershipPage<Membership>> OwnerListAsync(Guid company, int page, int size, CancellationToken ct)
    { await actor.OwnerAsync(company, ct); return await store.PageAsync<Membership>(x => x.CompanyId == company, x => x.MembershipId, page, size, ct); }
    public async Task<IReadOnlyList<MembershipHistory>> HistoryAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); await FindAsync(tenant, id, ct);
        return (await store.ListAsync<MembershipHistory>(x => x.MembershipId == id, ct)).OrderBy(x => x.OccurredAt).ThenBy(x => x.HistoryId).ToArray();
    }
    private async Task<Membership> FindAsync(Guid tenant, Guid id, CancellationToken ct) =>
        await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    public async Task<IReadOnlyList<MembershipHistory>> OwnerHistoryAsync(Guid company, Guid id, CancellationToken ct)
    {
        await OwnerGetAsync(company, id, ct);
        return (await store.ListAsync<MembershipHistory>(x => x.MembershipId == id, ct)).OrderBy(x => x.OccurredAt).ThenBy(x => x.HistoryId).ToArray();
    }
    public async Task<Membership> TransitionAsync(Guid tenant, Guid id, MembershipStatus target, MembershipActionInput input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); MembershipManagementRules.Reason(input.Reason);
        return await store.SerializedAsync(tenant, async () =>
        {
            var member = await LockedAsync(tenant, id, input, ct);
            Rules.Require(MembershipManagementRules.Transition(member.Status, target), 409, "INVALID_MEMBERSHIP_TRANSITION");
            await NoPendingPaymentAsync(id, ct);
            return await ApplyAsync(member, target, target == MembershipStatus.SUSPENDED ? "SUSPENDED" : "TERMINATED", input.Reason.Trim(), ct);
        }, ct);
    }
    public async Task<Membership> RestoreAsync(Guid tenant, Guid id, VersionCommand input, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await store.SerializedAsync(tenant, async () =>
        {
            var member = await LockedAsync(tenant, id, input, ct);
            Rules.Require(member.Status == MembershipStatus.SUSPENDED, 409, "INVALID_MEMBERSHIP_TRANSITION");
            // Money that arrived during the suspension is not an open payment: its term starts with the restore.
            var received = await deferred.PaidPendingAsync(member, ct);
            await NoPendingPaymentAsync(id, ct, received.Select(x => x.SubscriptionId).ToArray());
            var now = clock.GetUtcNow();
            var paid = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PAID
                && x.ReplacedAt == null && x.BillingInvoiceId != null && x.StartsAt <= now && x.EndsAt > now, ct);
            Rules.Require(member.EndsAt <= now || member.EndsAt is null || paid.Count > 0 || received.Count > 0, 409, "PAID_MEMBERSHIP_TERM_REQUIRED");
            // Unfreezing an expired term permits buying again, never grants unpaid access.
            var target = member.EndsAt > now && paid.Count > 0 ? MembershipStatus.ACTIVE
                : member.StartsAt is null ? MembershipStatus.PENDING_FEE : MembershipStatus.EXPIRED;
            if (target is MembershipStatus.ACTIVE or MembershipStatus.PENDING_FEE || received.Count > 0) await quota.EnsureAvailableAsync(tenant, ct);
            var restored = await ApplyAsync(member, target, "RESTORED", null, ct);
            if (await deferred.ActivateDeferredAsync(restored, received, ct) > 0) await store.SaveAsync(ct);
            return restored;
        }, ct);
    }
    public async Task<Membership> LeaveAsync(Guid company, Guid id, VersionCommand input, CancellationToken ct)
    {
        var existing = await OwnerGetAsync(company, id, ct);
        return await store.SerializedAsync(existing.TenantId, async () =>
        {
            var member = await LockedAsync(existing.TenantId, id, input, ct);
            Rules.Require(member.CompanyId == company, 404, "MEMBERSHIP_NOT_FOUND");
            Rules.Require(member.Status != MembershipStatus.CANCELLED, 409, "INVALID_MEMBERSHIP_TRANSITION");
            await NoPendingPaymentAsync(id, ct);
            return await ApplyAsync(member, MembershipStatus.CANCELLED, "LEFT", null, ct);
        }, ct);
    }
    private async Task<Membership> LockedAsync(Guid tenant, Guid id, VersionCommand input, CancellationToken ct)
    {
        var member = await store.LockMembershipAsync(id, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        Rules.Version(member.Version, input.Version); return member;
    }
    private async Task NoPendingPaymentAsync(Guid id, CancellationToken ct, IReadOnlyCollection<Guid>? paid = null) => Rules.Require(
        (await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PENDING, ct))
            .All(x => paid?.Contains(x.SubscriptionId) == true), 409, "MEMBERSHIP_PAYMENT_IN_PROGRESS");
    private async Task<Membership> ApplyAsync(Membership member, MembershipStatus target, string action, string? reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow(); var from = member.Status;
        member.Status = target; member.UpdatedAt = now; store.Touch(member);
        store.Add(MembershipBillingRules.History(member, action, from, actor.AccountId, now, reason));
        store.Add(MembershipBillingRules.Fact(member, MembershipNotifications.StatusChanged,
            new { member.MembershipId, member.TenantId, member.CompanyId, action, reason, status = target.ToString() }, now));
        await store.SaveAsync(ct); return member;
    }
}
