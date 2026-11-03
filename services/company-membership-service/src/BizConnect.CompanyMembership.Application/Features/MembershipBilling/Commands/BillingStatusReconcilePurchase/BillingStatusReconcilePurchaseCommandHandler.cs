using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusReconcilePurchase;
public sealed class BillingStatusReconcilePurchaseCommandHandler(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, IMembershipStore memberships, MediatR.ISender mediator) : BillingInvoiceStatusHandlerContext(store, clock, billing, memberships, mediator), IRequestHandler<BillingStatusReconcilePurchaseCommand>
{
    public async Task Handle(BillingStatusReconcilePurchaseCommand request, CancellationToken ct)
    {
        var subscriptionId = request.subscriptionId;
        var candidate = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        var membership = await store.FindAsync<Membership>(x => x.MembershipId == candidate.MembershipId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        await store.SerializedAsync(subscriptionId, async () =>
        {
            var member = await memberships.LockMembershipAsync(membership.MembershipId, membership.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            var term = await memberships.LockPackageSubscriptionAsync(subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
            if (term.Status != PackageSubscriptionStatus.PENDING || term.BillingInvoiceId is null)
                return false;
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct) ?? throw new BusinessException(503, "BILLING_INVOICE_NOT_FOUND");
            Rules.Require(current.InvoiceId == term.BillingInvoiceId && current.TenantId == member.TenantId && current.SourceType == "MEMBERSHIP_FEE" && current.SourceId == term.SubscriptionId && current.PayerType == "COMPANY" && current.PayerId == member.CompanyId && current.PayeeType == "TENANT" && current.PayeeId == member.TenantId && current.DueAt == term.DueAt, 409, "BILLING_CORRELATION_CONFLICT");
            var error = await ApplyCurrentAsync(member, term, current, "RECONCILED_BILLING_PAID", ct);
            if (error is not null)
                throw new BusinessException(409, error);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
