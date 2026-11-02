using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusAdvanceScheduled;
public sealed class BillingStatusAdvanceScheduledCommandHandler(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, IMembershipStore memberships, MediatR.ISender mediator) : BillingInvoiceStatusHandlerContext(store, clock, billing, memberships, mediator), IRequestHandler<BillingStatusAdvanceScheduledCommand, bool>
{
    public Task<bool> Handle(BillingStatusAdvanceScheduledCommand request, CancellationToken ct)
    {
        var membershipId = request.membershipId;
        var tenantId = request.tenantId;
        return store.SerializedAsync(tenantId, async () =>
        {
            var member = await memberships.LockMembershipAsync(membershipId, tenantId, ct);
            if (member?.Status != MembershipStatus.ACTIVE)
                return false;
            var now = clock.GetUtcNow();
            var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == membershipId && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now && x.BillingInvoiceId != null, ct);
            var term = terms.OrderByDescending(x => x.StartsAt).ThenBy(x => x.SubscriptionId).FirstOrDefault();
            if (term is null || member.BillingInvoiceId == term.BillingInvoiceId)
                return false;
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            member.PackageId = offer.PackageId;
            member.BillingInvoiceId = term.BillingInvoiceId;
            member.UpdatedAt = now;
            store.Touch(member);
            store.Add(MembershipBillingRules.History(member, "PACKAGE_TERM_STARTED", member.Status, null, now, "PREPAID_NEXT_TERM"));
            store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1", new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, term.SubscriptionId, term.PackageVersionId, member.EndsAt }, now));
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
