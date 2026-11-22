using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeInsights(FakeCompanyStore store) : IInsightsStore, IEngagementSignalReader, IEngagementMemberReader
{
    public DateTimeOffset Captured { get; set; } = TestData.Now;
    public List<string> Calls { get; } = [];
    public Exception? Failure { get; set; }
    public Task<T> InSnapshotAsync<T>(Func<DateTimeOffset,CancellationToken,Task<T>> work,CancellationToken ct) { Calls.Add("snapshot"); if(Failure is not null) throw Failure; return work(Captured,ct); }
    public Task<int> CreatedCountAsync(Guid tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct) => Task.FromResult(store.Rows<Membership>().Count(m=>m.TenantId==tenant && m.CreatedAt>=start && m.CreatedAt<end));
    public Task<int> StatusCountAsync(Guid tenant,MembershipStatus status,CancellationToken ct) => Task.FromResult(store.Rows<Membership>().Count(m=>m.TenantId==tenant && m.Status==status));
    public Task<MembershipPackageCount[]> PackageCountsAsync(Guid tenant,CancellationToken ct) => Task.FromResult((from m in store.Rows<Membership>() join p in store.Rows<MembershipPackage>() on m.PackageId equals p.PackageId where m.TenantId==tenant && m.Status==MembershipStatus.ACTIVE group m by new { m.PackageId,p.Name } into g select new MembershipPackageCount(g.Key.PackageId,g.Key.Name,g.Count())).OrderBy(p=>p.PackageId).Take(101).ToArray());
    public Task<MembershipHistory[]> HistoryAsync(Guid tenant,Guid? after,int size,CancellationToken ct) { Calls.Add("history"); var members=store.Rows<Membership>().Where(m=>m.TenantId==tenant).Select(m=>m.MembershipId).ToArray(); return Task.FromResult(store.Rows<MembershipHistory>().Where(h=>members.Contains(h.MembershipId) && (after==null || StringComparer.Ordinal.Compare(h.HistoryId.ToString("D"),after.Value.ToString("D"))>0)).OrderBy(h=>h.HistoryId.ToString("D"),StringComparer.Ordinal).Take(size+1).ToArray()); }
    public Task<T> ReadAsync<T>(ReadEngagementSignalsQuery request,Func<MembershipPackageSubscription[],Guid[]> versionsFor,Func<EngagementSignalSnapshot,T> select,CancellationToken ct)
    {
        Calls.Add("signals"); if(Failure is not null) throw Failure;
        var member=store.Rows<Membership>().SingleOrDefault(m=>m.TenantId==request.Tenant && m.CompanyId==request.Company); var terms=store.Rows<MembershipPackageSubscription>().Where(t=>t.MembershipId==member?.MembershipId && t.Status==PackageSubscriptionStatus.PAID).ToArray(); var ids=versionsFor(terms);
        return Task.FromResult(select(new(Captured,member?.MembershipId,terms,store.Rows<MembershipPackageVersion>().Where(v=>ids.Contains(v.PackageVersionId)).ToDictionary(v=>v.PackageVersionId))));
    }
    public Task<EngagementMemberPage> ActiveAsync(Guid? tenant,Guid? after,int size,CancellationToken ct)
    {
        Calls.Add("members"); if(Failure is not null) throw Failure;
        var rows=store.Rows<Membership>().Where(m=>(m.Status is MembershipStatus.ACTIVE or MembershipStatus.EXPIRED) && (tenant==null || m.TenantId==tenant) && (after==null || StringComparer.Ordinal.Compare(m.MembershipId.ToString("D"),after.Value.ToString("D"))>0) && store.Rows<MembershipPackageSubscription>().Any(t=>t.MembershipId==m.MembershipId && t.Status==PackageSubscriptionStatus.PAID && t.StartsAt<=DateTimeOffset.UtcNow && t.EndsAt!=null)).OrderBy(m=>m.MembershipId.ToString("D"),StringComparer.Ordinal).Take(size+1).Select(m=>new EngagementMember(m.TenantId,m.CompanyId,m.MembershipId)).ToArray();
        return Task.FromResult(new EngagementMemberPage(rows.Take(size).ToArray(),rows.Length>size ? rows[size-1].MembershipId : null));
    }
}
