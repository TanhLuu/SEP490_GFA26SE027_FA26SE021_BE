using BizConnect.CompanyMembership.Application.Features.PublicLanding;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakePublicLanding(FakeCompanyStore store) : IPublicLandingStore
{
    public List<(Guid Tenant,int Limit)> FeaturedCalls { get; } = [];
    public Task<List<MembershipPackage>> PackagesAsync(Guid tenant,CancellationToken ct) => Task.FromResult(store.Rows<MembershipPackage>().Where(p=>p.TenantId==tenant && p.Status==ActiveStatus.ACTIVE).OrderBy(p=>p.Price).ThenBy(p=>p.Name).ToList());
    public Task<Dictionary<Guid,MembershipPackageVersion>> VersionsAsync(Guid[] ids,CancellationToken ct) => Task.FromResult(store.Rows<MembershipPackageVersion>().Where(v=>ids.Contains(v.PackageVersionId)).ToDictionary(v=>v.PackageVersionId));
    public Task<IReadOnlyList<PublicMember>> FeaturedAsync(Guid tenant,int limit,CancellationToken ct)
    {
        FeaturedCalls.Add((tenant,limit)); var rows=from m in store.Rows<Membership>() join c in store.Rows<Company>() on m.CompanyId equals c.CompanyId where m.TenantId==tenant && m.Status==MembershipStatus.ACTIVE && c.Status==CompanyStatus.ACTIVE orderby c.DisplayName,c.CompanyId select new PublicMember(c.CompanyId,c.DisplayName);
        return Task.FromResult<IReadOnlyList<PublicMember>>(rows.Take(limit).ToArray());
    }
    public Task<int> ActiveCountAsync(Guid tenant,CancellationToken ct) => Task.FromResult(store.Rows<Membership>().Count(m=>m.TenantId==tenant && m.Status==MembershipStatus.ACTIVE));
}
