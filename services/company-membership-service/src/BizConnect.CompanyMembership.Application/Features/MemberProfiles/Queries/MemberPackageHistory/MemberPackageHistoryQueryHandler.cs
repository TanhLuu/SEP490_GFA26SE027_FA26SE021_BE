using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;
public sealed class MemberPackageHistoryQueryHandler(ICompanyDataStore store, IBusinessActor actor, ICompanyOwnerLookup owners, IDocumentStorage storage, MediatR.ISender mediator) : MemberProfileContext(store, actor, owners, storage, mediator), IRequestHandler<MemberPackageHistoryQuery, IReadOnlyList<MemberPackageTerm>>
{
    public async Task<IReadOnlyList<MemberPackageTerm>> Handle(MemberPackageHistoryQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var id = request.id;
        await MemberAsync(tenant, id, ct);
        var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id, ct);
        var ids = terms.Select(x => x.PackageVersionId).Distinct().ToArray();
        var versions = await store.ListAsync<MembershipPackageVersion>(x => ids.Contains(x.PackageVersionId), ct);
        return terms.OrderByDescending(x => x.CreatedAt).Select(x => new MemberPackageTerm(versions.Single(v => v.PackageVersionId == x.PackageVersionId).Name, x.Status, x.CreatedAt, x.StartsAt, x.EndsAt, x.BillingInvoiceId)).ToArray();
    }
}
