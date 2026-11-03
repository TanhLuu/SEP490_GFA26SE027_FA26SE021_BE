using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue;
public sealed class PackageExpireOverdueCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MediatR.ISender quota, ITargetTenantValidation tenants, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, MediatR.ISender? allowances = null) : MembershipPackageContext(store, actor, clock, billing, quota, tenants, promotions, memberships, mediator, allowances), IRequestHandler<PackageExpireOverdueCommand, bool>
{
    public async Task<bool> Handle(PackageExpireOverdueCommand request, CancellationToken ct)
    {
        var subscriptionId = request.subscriptionId;
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == subscriptionId, ct);
        if (term is null || term.Status != PackageSubscriptionStatus.PENDING || term.DueAt > clock.GetUtcNow())
            return false;
        var member = await store.FindAsync<Membership>(x => x.MembershipId == term.MembershipId, ct);
        if (member is null)
            return false;
        if (term.BillingInvoiceId is null && (await ProvisionAsync(member, term, ct)).InvoiceProvisioningStatus != "PROVISIONED")
        {
            // Billing never accepted this purchase: nothing can be paid, so it ends here.
            if (await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct)is not null)
                return false;
            return await store.SerializedAsync(member.TenantId, async () =>
            {
                var locked = await memberships.LockMembershipAsync(member.MembershipId, member.TenantId, ct);
                var current = await memberships.LockPackageSubscriptionAsync(subscriptionId, ct);
                if (locked is null || current is null || current.Status != PackageSubscriptionStatus.PENDING || current.BillingInvoiceId is not null)
                    return false;
                current.Status = PackageSubscriptionStatus.VOID;
                Voided(locked, null, PackageVoidReasons.Overdue, true);
                await store.SaveAsync(ct);
                return true;
            }, ct);
        }

        try
        {
            await CancelCoreAsync(member, subscriptionId, PackageVoidReasons.Overdue, null, true, ct);
            return true;
        }
        catch (BusinessException collected)when (collected.Code is "PACKAGE_PAYMENT_ALREADY_COLLECTED" or "PACKAGE_PURCHASE_NOT_PENDING")
        {
            return false;
        }
    }
}
