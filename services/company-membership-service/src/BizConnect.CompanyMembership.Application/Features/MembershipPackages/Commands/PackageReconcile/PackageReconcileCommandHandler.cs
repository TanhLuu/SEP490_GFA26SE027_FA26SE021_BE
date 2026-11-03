using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageReconcile;
public sealed class PackageReconcileCommandHandler(BillingInvoiceStatusHandlerActions billingInvoiceStatusHandlerActions, MembershipPackageActions actions, ICompanyDataStore store) : IRequestHandler<PackageReconcileCommand, PackageSubscriptionView>
{
    public async Task<PackageSubscriptionView> Handle(PackageReconcileCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var subscriptionId = request.subscriptionId;
        var member = await actions.OwnerAsync(company, memberId, ct);
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.SubscriptionId == subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        await billingInvoiceStatusHandlerActions.BillingStatusReconcilePurchaseAsync(term.SubscriptionId, ct);
        var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
        return new(term, offer);
    }
}
