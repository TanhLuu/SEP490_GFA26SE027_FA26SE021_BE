using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageHistory;
public sealed class PackageHistoryQueryHandler(MembershipPackageActions actions, ICompanyDataStore store) : IRequestHandler<PackageHistoryQuery, IReadOnlyList<PackageSubscriptionView>>
{
    public async Task<IReadOnlyList<PackageSubscriptionView>> Handle(PackageHistoryQuery request, CancellationToken ct)
    {
        var company = request.company;
        var memberId = request.memberId;
        await actions.OwnerAsync(company, memberId, ct);
        var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == memberId, ct);
        var ids = terms.Select(x => x.PackageVersionId).ToArray();
        var versions = (await store.ListAsync<MembershipPackageVersion>(x => ids.Contains(x.PackageVersionId), ct)).ToDictionary(x => x.PackageVersionId);
        return terms.OrderByDescending(x => x.CreatedAt).Select(x => new PackageSubscriptionView(x, versions[x.PackageVersionId])).ToArray();
    }
}
