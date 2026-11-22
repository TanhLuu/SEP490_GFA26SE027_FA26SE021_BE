using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageAssociationCancel;
public sealed class PackageAssociationCancelCommandHandler(MembershipPackageActions actions, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<PackageAssociationCancelCommand, PackageSubscriptionView>
{
    public async Task<PackageSubscriptionView> Handle(PackageAssociationCancelCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var memberId = request.memberId;
        var subscriptionId = request.subscriptionId;
        await actor.AssociationAsync(tenant, ct);
        var original = await store.FindAsync<Membership>(x => x.MembershipId == memberId && x.TenantId == tenant, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        return await actions.CancelCoreAsync(original, subscriptionId, PackageVoidReasons.AssociationCancelled, actor.AccountId, true, ct);
    }
}
