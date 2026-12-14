using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;
public sealed class MemberPackageHistoryQueryHandler(MemberProfileActions actions, ICompanyDataStore store) : IRequestHandler<MemberPackageHistoryQuery, IReadOnlyList<MemberPackageTerm>>
{
    public async Task<IReadOnlyList<MemberPackageTerm>> Handle(MemberPackageHistoryQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var id = request.id;
        await actions.MemberAsync(tenant, id, ct);
        var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id, ct);
        var ids = terms.Select(x => x.PackageVersionId).Distinct().ToArray();
        var versions = await store.ListAsync<MembershipPackageVersion>(x => ids.Contains(x.PackageVersionId), ct);
        return terms.OrderByDescending(x => x.CreatedAt).Select(x => new MemberPackageTerm(versions.Single(v => v.PackageVersionId == x.PackageVersionId).Name, x.Status, x.CreatedAt, x.StartsAt, x.EndsAt, x.BillingInvoiceId, x.ReplacedAt)).ToArray();
    }
}
