using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusActivateDeferredForMembership;
public sealed class BillingStatusActivateDeferredForMembershipCommandHandler(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, IMembershipStore memberships, MediatR.ISender mediator) : BillingInvoiceStatusHandlerContext(store, clock, billing, memberships, mediator), IRequestHandler<BillingStatusActivateDeferredForMembershipCommand, int>
{
    public async Task<int> Handle(BillingStatusActivateDeferredForMembershipCommand request, CancellationToken ct)
    {
        var member = request.member;
        var paid = request.paid;
        if (paid.Count == 0 || member.Status is MembershipStatus.CANCELLED or MembershipStatus.SUSPENDED)
            return 0;
        if (await store.FindAsync<Company>(x => x.CompanyId == member.CompanyId && x.Status == CompanyStatus.SUSPENDED, ct)is not null)
            return 0;
        var activated = 0;
        foreach (var candidate in paid)
        {
            var term = await memberships.LockPackageSubscriptionAsync(candidate.SubscriptionId, ct) ?? candidate;
            if (term.Status != PackageSubscriptionStatus.PENDING || term.BillingInvoiceId is not { } invoice)
                continue;
            if (await ActivateAsync(member, term, invoice, "DEFERRED_BILLING_PAID", ct)is null)
                activated++;
        }

        return activated;
    }
}
