using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Queries.BillingStatusPaidPending;
public sealed class BillingStatusPaidPendingQueryHandler(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, IMembershipStore memberships, MediatR.ISender mediator) : BillingInvoiceStatusHandlerContext(store, clock, billing, memberships, mediator), IRequestHandler<BillingStatusPaidPendingQuery, IReadOnlyList<MembershipPackageSubscription>>
{
    public async Task<IReadOnlyList<MembershipPackageSubscription>> Handle(BillingStatusPaidPendingQuery request, CancellationToken ct)
    {
        var member = request.member;
        var pending = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PENDING && x.BillingInvoiceId != null, ct);
        var paid = new List<MembershipPackageSubscription>();
        foreach (var term in pending.OrderBy(x => x.CreatedAt).ThenBy(x => x.SubscriptionId))
        {
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct);
            if (current is { Status: "PAID", SourceType: "MEMBERSHIP_FEE", PayerType: "COMPANY" } && current.InvoiceId == term.BillingInvoiceId && current.PayerId == member.CompanyId && current.PayeeId == member.TenantId)
                paid.Add(term);
        }

        return paid;
    }
}
