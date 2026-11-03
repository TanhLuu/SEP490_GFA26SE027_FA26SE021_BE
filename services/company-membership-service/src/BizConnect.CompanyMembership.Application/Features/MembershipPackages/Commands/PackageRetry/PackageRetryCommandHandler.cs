using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;
public sealed class PackageRetryCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MediatR.ISender quota, ITargetTenantValidation tenants, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, MediatR.ISender? allowances = null) : MembershipPackageContext(store, actor, clock, billing, quota, tenants, promotions, memberships, mediator, allowances), IRequestHandler<PackageRetryCommand, PackagePurchaseResult>
{
    public async Task<PackagePurchaseResult> Handle(PackageRetryCommand request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        var subscriptionId = request.subscriptionId;
        var member = await OwnerAsync(company, memberId, ct);
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId && x.SubscriptionId == subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        return await ProvisionAsync(member, term, ct);
    }
}
