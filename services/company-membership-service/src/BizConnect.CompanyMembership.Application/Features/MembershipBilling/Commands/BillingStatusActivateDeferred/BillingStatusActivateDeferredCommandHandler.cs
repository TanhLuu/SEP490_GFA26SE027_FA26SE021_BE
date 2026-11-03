using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferred;
public sealed class BillingStatusActivateDeferredCommandHandler(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, IMembershipStore memberships, MediatR.ISender mediator) : BillingInvoiceStatusHandlerContext(store, clock, billing, memberships, mediator), IRequestHandler<BillingStatusActivateDeferredCommand, int>
{
    public async Task<int> Handle(BillingStatusActivateDeferredCommand request, CancellationToken ct)
    {
        var companyId = request.companyId;
        var members = (await store.ListAsync<Membership>(x => x.CompanyId == companyId, ct)).ToDictionary(x => x.MembershipId);
        var ids = members.Keys.ToArray();
        var pending = await store.ListAsync<MembershipPackageSubscription>(x => ids.Contains(x.MembershipId) && x.Status == PackageSubscriptionStatus.PENDING && x.BillingInvoiceId != null, ct);
        var activated = 0;
        foreach (var candidate in pending.OrderBy(x => x.CreatedAt).ThenBy(x => x.SubscriptionId))
        {
            var member = await memberships.LockMembershipAsync(candidate.MembershipId, members[candidate.MembershipId].TenantId, ct);
            var term = await memberships.LockPackageSubscriptionAsync(candidate.SubscriptionId, ct) ?? candidate;
            if (member is null || term.Status != PackageSubscriptionStatus.PENDING || member.Status is MembershipStatus.CANCELLED or MembershipStatus.SUSPENDED)
                continue;
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct);
            if (current is null || current.InvoiceId != term.BillingInvoiceId || current.SourceType != "MEMBERSHIP_FEE" || current.PayerType != "COMPANY" || current.PayerId != member.CompanyId || current.PayeeId != member.TenantId)
                continue;
            if (current.Status == "VOID")
            {
                Void(member, term, current.InvoiceId);
                continue;
            }

            if (current.Status != "PAID")
                continue;
            if (await ActivateAsync(member, term, current.InvoiceId, "DEFERRED_BILLING_PAID", ct)is null)
                activated++;
        }

        return activated;
    }
}
