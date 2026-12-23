using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
internal static class MembershipPackageTransitions
{
    /// <summary>The pending purchase ended unpaid. Someone whose paid coverage is over is expired again, as before the purchase
    /// (no member seat is held); a member who never paid keeps waiting for the first fee; a running term is untouched.</summary>
    public static async Task EndUnpaidAsync(ICompanyDataStore store, Membership member, Guid? invoiceId, DateTimeOffset now, CancellationToken ct)
    {
        if (member.Status != MembershipStatus.PENDING_FEE)
            return;
        if (member.BillingInvoiceId == invoiceId)
            member.BillingInvoiceId = null;
        if (member.EndsAt <= now)
        {
            member.Status = MembershipStatus.EXPIRED;
            var last = (await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PAID, ct))
                .OrderByDescending(x => x.ReplacedAt ?? x.EndsAt).ThenByDescending(x => x.StartsAt).FirstOrDefault();
            if (last is not null && await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == last.PackageVersionId, ct) is { } version)
            {
                member.PackageId = version.PackageId;
                member.BillingInvoiceId = last.BillingInvoiceId;
            }
        }

        member.UpdatedAt = now;
        store.Touch(member);
    }

    public static async Task ApplyNowAsync(ICompanyDataStore store, IMembershipStore memberships, Membership member, MembershipPackageSubscription target, MembershipPackageVersion offer, DateTimeOffset now, string source, CancellationToken ct)
    {
        var paid = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null, ct);
        foreach (var old in paid.Where(x => x.SubscriptionId != target.SubscriptionId && x.StartsAt <= now && x.EndsAt > now))
        {
            var current = await memberships.LockPackageSubscriptionAsync(old.SubscriptionId, ct) ?? throw new BusinessException(409, "PACKAGE_TERM_CHANGED");
            current.ReplacedAt = now;
        }

        target.StartsAt = now;
        target.EndsAt = PackageTermRules.End(now, offer.BillingCycle);
        target.Status = PackageSubscriptionStatus.PAID;
        var lastEnd = target.EndsAt.Value;
        // Older data can contain several prepaid terms. Preserve every paid cycle in chronological order.
        foreach (var next in paid.Where(x => x.SubscriptionId != target.SubscriptionId && x.StartsAt > now).OrderBy(x => x.StartsAt).ThenBy(x => x.SubscriptionId))
        {
            var queued = await memberships.LockPackageSubscriptionAsync(next.SubscriptionId, ct) ?? throw new BusinessException(409, "PACKAGE_TERM_CHANGED");
            var version = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == queued.PackageVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            queued.StartsAt = lastEnd;
            queued.EndsAt = PackageTermRules.End(lastEnd, version.BillingCycle);
            lastEnd = queued.EndsAt.Value;
        }

        // The old term may have run out while this purchase was being paid. Callers never apply it to a suspended or left member.
        var from = member.Status;
        member.Status = MembershipStatus.ACTIVE;
        member.StartsAt ??= now;
        member.ActivatedAt ??= now;
        member.PackageId = offer.PackageId;
        member.BillingInvoiceId = target.BillingInvoiceId;
        member.EndsAt = lastEnd;
        member.UpdatedAt = now;
        store.Touch(member);
        store.Add(MembershipBillingRules.History(member, "PACKAGE_APPLIED_IMMEDIATELY", from, null, now, source));
        store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1", new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, target.SubscriptionId, target.PackageVersionId, member.EndsAt }, now));
    }
}
