using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages;
internal static class MembershipPackageTransitions
{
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

        member.PackageId = offer.PackageId;
        member.BillingInvoiceId = target.BillingInvoiceId;
        member.EndsAt = lastEnd;
        member.UpdatedAt = now;
        store.Touch(member);
        store.Add(MembershipBillingRules.History(member, "PACKAGE_APPLIED_IMMEDIATELY", member.Status, null, now, source));
        store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1", new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, target.SubscriptionId, target.PackageVersionId, member.EndsAt }, now));
    }
}
