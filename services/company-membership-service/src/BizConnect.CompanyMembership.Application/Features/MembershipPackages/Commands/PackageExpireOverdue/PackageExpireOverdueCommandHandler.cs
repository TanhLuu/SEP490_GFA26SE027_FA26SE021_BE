using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageExpireOverdue;
public sealed class PackageExpireOverdueCommandHandler(MembershipPackageActions actions, ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, IMembershipStore memberships) : IRequestHandler<PackageExpireOverdueCommand, bool>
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
        if (term.BillingInvoiceId is null && (await actions.ProvisionAsync(member, term, ct)).InvoiceProvisioningStatus != "PROVISIONED")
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
                await actions.VoidedAsync(locked, null, null, PackageVoidReasons.Overdue, true, ct);
                await store.SaveAsync(ct);
                return true;
            }, ct);
        }

        try
        {
            await actions.CancelCoreAsync(member, subscriptionId, PackageVoidReasons.Overdue, null, true, ct);
            return true;
        }
        catch (BusinessException collected)when (collected.Code is "PACKAGE_PAYMENT_ALREADY_COLLECTED" or "PACKAGE_PURCHASE_NOT_PENDING")
        {
            return false;
        }
    }
}
