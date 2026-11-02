using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel;
public sealed class PackageAssociationCancelCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MediatR.ISender quota, ITargetTenantValidation tenants, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, MediatR.ISender? allowances = null) : MembershipPackageContext(store, actor, clock, billing, quota, tenants, promotions, memberships, mediator, allowances), IRequestHandler<PackageAssociationCancelCommand, PackageSubscriptionView>
{
    public async Task<PackageSubscriptionView> Handle(PackageAssociationCancelCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var memberId = request.memberId;
        var subscriptionId = request.subscriptionId;
        await actor.AssociationAsync(tenant, ct);
        var original = await store.FindAsync<Membership>(x => x.MembershipId == memberId && x.TenantId == tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        return await CancelCoreAsync(original, subscriptionId, PackageVoidReasons.AssociationCancelled, actor.AccountId, true, ct);
    }
}
