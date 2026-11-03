using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageActivateNow;
public sealed class PackageActivateNowCommandHandler(MembershipPackageActions actions, ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, ITargetTenantValidation tenants, IMembershipStore memberships) : IRequestHandler<PackageActivateNowCommand, PackageSubscriptionView>
{
    public async Task<PackageSubscriptionView> Handle(PackageActivateNowCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var subscriptionId = request.subscriptionId;
        var input = request.input;
        Rules.Require(input.AcceptRemainingTimeLoss, 400, "REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED");
        var original = await actions.OwnerAsync(company, memberId, ct);
        return await store.SerializedAsync(original.TenantId, async () =>
        {
            var member = await memberships.LockMembershipAsync(memberId, original.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            await MembershipRules.TenantAsync(tenants, member.TenantId, ct);
            Rules.Require(member.Status == MembershipStatus.ACTIVE && await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct)is not null, 409, "PACKAGE_CHANGE_NOT_ALLOWED");
            var term = await memberships.LockPackageSubscriptionAsync(subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
            Rules.Require(term.MembershipId == memberId && term.Status == PackageSubscriptionStatus.PAID && term.ReplacedAt == null && term.BillingInvoiceId != null, 409, "PAID_PACKAGE_REQUIRED");
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            if (member.BillingInvoiceId == term.BillingInvoiceId && term.StartsAt <= clock.GetUtcNow())
                return new PackageSubscriptionView(term, offer);
            var reference = await actions.ReferenceAsync(memberId, ct);
            Rules.Require(reference is { ReplacedAt: null } && reference.StartsAt <= clock.GetUtcNow() && reference.EndsAt > clock.GetUtcNow(), 409, "PACKAGE_CHANGE_NOT_ALLOWED");
            Rules.Require(await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.Status == PackageSubscriptionStatus.PENDING, ct)is null, 409, "PENDING_PACKAGE_PURCHASE_EXISTS");
            var invoice = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct) ?? throw new BusinessException(503, "BILLING_INVOICE_NOT_FOUND");
            MembershipBillingRules.Correlate(invoice, new(term.SubscriptionId, member.TenantId, company, offer.PackageId, term.DueAt, offer.PackageVersionId, offer.Price, offer.BillingCycle, term.DiscountAmount > 0 ? term.DiscountAmount : null, term.PromotionName, term.PromotionId));
            Rules.Require(invoice.Status == "PAID" && invoice.InvoiceId == term.BillingInvoiceId, 409, "PAID_PACKAGE_REQUIRED");
            var future = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt > clock.GetUtcNow(), ct);
            Rules.Require(future.OrderBy(x => x.StartsAt).ThenBy(x => x.SubscriptionId).FirstOrDefault()?.SubscriptionId == subscriptionId, 409, "EARLIEST_PREPAID_PACKAGE_REQUIRED");
            await MembershipPackageTransitions.ApplyNowAsync(store, memberships, member, term, offer, clock.GetUtcNow(), "BUYER_APPLIED_PREPAID_TERM", ct);
            await store.SaveAsync(ct);
            return new PackageSubscriptionView(term, offer);
        }, ct);
    }
}
