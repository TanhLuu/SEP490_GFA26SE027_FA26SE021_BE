using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public sealed class MembershipLifecycleActions(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries, IMembershipStore memberships, MembershipDisplayReaderActions display)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ICompanyQueryStore queries = queries;
    private readonly IMembershipStore memberships = memberships;
    public async Task<Membership> FindAsync(Guid tenant, Guid id, CancellationToken ct) => await store.FindAsync<Membership>(x => x.TenantId == tenant && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    public async Task<Membership> LockedAsync(Guid tenant, Guid id, VersionCommand input, CancellationToken ct)
    {
        var member = await memberships.LockMembershipAsync(id, tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        Rules.Version(member.Version, input.Version);
        return member;
    }

    public async Task NoPendingPaymentAsync(Guid id, CancellationToken ct, IReadOnlyCollection<Guid>? paid = null) => Rules.Require((await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PENDING, ct)).All(x => paid?.Contains(x.SubscriptionId) == true), 409, "MEMBERSHIP_PAYMENT_IN_PROGRESS");
    public async Task<Membership> ApplyAsync(Membership member, MembershipStatus target, string action, string? reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (target == MembershipStatus.CANCELLED)
            await EndPaidTermsAsync(member.MembershipId, now, ct);

        var from = member.Status;
        member.Status = target;
        member.UpdatedAt = now;
        store.Touch(member);
        store.Add(MembershipBillingRules.History(member, action, from, actor.AccountId, now, reason));
        store.Add(MembershipBillingRules.Fact(member, MembershipNotifications.StatusChanged, new { member.MembershipId, member.TenantId, member.CompanyId, action, reason, status = target.ToString() }, now));
        await store.SaveAsync(ct);
        return member;
    }

    private async Task EndPaidTermsAsync(Guid membershipId, DateTimeOffset now, CancellationToken ct)
    {
        var terms = await store.ListAsync<MembershipPackageSubscription>(x =>
            x.MembershipId == membershipId && x.Status == PackageSubscriptionStatus.PAID &&
            x.ReplacedAt == null && x.EndsAt > now, ct);
        foreach (var term in terms)
        {
            var current = await memberships.LockPackageSubscriptionAsync(term.SubscriptionId, ct)
                ?? throw new BusinessException(409, "PACKAGE_TERM_CHANGED");
            // A prepaid term ends at its start, leaving no usable time. Keep the original paid dates.
            current.ReplacedAt = current.StartsAt > now ? current.StartsAt : now;
        }
    }

    /// <summary>Formerly the internal request MembershipLeaveCommand.</summary>
    public async Task<Membership> MembershipLeaveAsync(Guid company, Guid id, VersionCommand input, CancellationToken ct){
        var existing = await display.OwnedAsync(actor, company, id, ct);
        return await store.SerializedAsync(existing.TenantId, async () =>
        {
            var member = await LockedAsync(existing.TenantId, id, input, ct);
            Rules.Require(member.CompanyId == company, 404, "MEMBERSHIP_NOT_FOUND");
            Rules.Require(member.Status != MembershipStatus.CANCELLED, 409, "INVALID_MEMBERSHIP_TRANSITION");
            await NoPendingPaymentAsync(id, ct);
            return await ApplyAsync(member, MembershipStatus.CANCELLED, "LEFT", null, ct);
        }, ct);
    }
}
