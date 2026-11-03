using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipMaintenance;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.MembershipMaintenance.Commands.AdvanceMembershipTerms;
public sealed class AdvanceMembershipTermsCommandHandler(BillingInvoiceStatusHandlerActions billingInvoiceStatusHandlerActions, IMembershipMaintenanceStore maintenance, ICompanyDataStore store, IMembershipStore memberships, TimeProvider clock) : IRequestHandler<AdvanceMembershipTermsCommand>
{
    public async Task Handle(AdvanceMembershipTermsCommand request, CancellationToken stoppingToken)
    {
        var now = clock.GetUtcNow();
        var scheduled = await maintenance.ScheduledAsync(now, stoppingToken);
        foreach (var row in scheduled)
            await billingInvoiceStatusHandlerActions.BillingStatusAdvanceScheduledAsync(row.MembershipId, row.TenantId, stoppingToken);
        var expired = await maintenance.ExpiredAsync(now, stoppingToken);
        foreach (var row in expired)
            await store.SerializedAsync(row.TenantId, async () =>
            {
                var member = await memberships.LockMembershipAsync(row.MembershipId, row.TenantId, stoppingToken);
                if (member?.Status != MembershipStatus.ACTIVE || member.EndsAt is null || member.EndsAt > clock.GetUtcNow())
                    return false;
                var pending = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PENDING, stoppingToken);
                // A renewal keeps its reserved quota slot, but no unpaid period grants active access.
                member.Status = pending is null ? MembershipStatus.EXPIRED : MembershipStatus.PENDING_FEE;
                if (pending is not null)
                    member.BillingInvoiceId = pending.BillingInvoiceId;
                member.UpdatedAt = clock.GetUtcNow();
                store.Touch(member);
                store.Add(MembershipBillingRules.History(member, "PACKAGE_TERM_ENDED", MembershipStatus.ACTIVE, null, member.UpdatedAt, "PACKAGE_TERM_ENDED"));
                store.Add(MembershipBillingRules.Fact(member, "company.membership.expired.v1", new { member.MembershipId, member.TenantId, member.CompanyId }, member.UpdatedAt));
                await store.SaveAsync(stoppingToken);
                return true;
            }, stoppingToken);
    }
}
