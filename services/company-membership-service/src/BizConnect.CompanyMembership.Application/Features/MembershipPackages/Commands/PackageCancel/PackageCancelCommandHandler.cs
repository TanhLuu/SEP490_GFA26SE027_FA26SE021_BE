using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel;
public sealed class PackageCancelCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MediatR.ISender quota, ITargetTenantValidation tenants, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, MediatR.ISender? allowances = null) : MembershipPackageContext(store, actor, clock, billing, quota, tenants, promotions, memberships, mediator, allowances), IRequestHandler<PackageCancelCommand, PackageSubscriptionView>
{
    public async Task<PackageSubscriptionView> Handle(PackageCancelCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var subscriptionId = request.subscriptionId;
        var original = await OwnerAsync(company, memberId, ct);
        return await CancelCoreAsync(original, subscriptionId, PackageVoidReasons.BuyerCancelled, actor.AccountId, false, ct);
    }
}
