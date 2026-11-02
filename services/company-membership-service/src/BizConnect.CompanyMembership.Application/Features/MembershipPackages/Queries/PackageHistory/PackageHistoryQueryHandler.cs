using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory;
public sealed class PackageHistoryQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IBillingMembershipFeeClient billing, MediatR.ISender quota, ITargetTenantValidation tenants, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, MediatR.ISender? allowances = null) : MembershipPackageContext(store, actor, clock, billing, quota, tenants, promotions, memberships, mediator, allowances), IRequestHandler<PackageHistoryQuery, IReadOnlyList<PackageSubscriptionView>>
{
    public async Task<IReadOnlyList<PackageSubscriptionView>> Handle(PackageHistoryQuery request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        await OwnerAsync(company, memberId, ct);
        var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId, ct);
        var ids = terms.Select(x => x.PackageVersionId).ToArray();
        var versions = (await store.ListAsync<MembershipPackageVersion>(x => ids.Contains(x.PackageVersionId), ct)).ToDictionary(x => x.PackageVersionId);
        return terms.OrderByDescending(x => x.CreatedAt).Select(x => new PackageSubscriptionView(x, versions[x.PackageVersionId])).ToArray();
    }
}
