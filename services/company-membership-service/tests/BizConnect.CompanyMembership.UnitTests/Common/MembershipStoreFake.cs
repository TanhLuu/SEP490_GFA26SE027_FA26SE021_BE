using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeMemberships(FakeCompanyStore store) : IMembershipStore
{
    public List<(string Kind,Guid Id,Guid? Tenant)> Locks { get; } = [];
    public Task<Membership?> LockMembershipAsync(Guid id,Guid tenant,CancellationToken ct) { Locks.Add(("member",id,tenant)); return store.FindAsync<Membership>(m=>m.MembershipId==id && m.TenantId==tenant,ct); }
    public Task<MembershipPackageSubscription?> LockPackageSubscriptionAsync(Guid id,CancellationToken ct) { Locks.Add(("term",id,null)); return store.FindAsync<MembershipPackageSubscription>(s=>s.SubscriptionId==id,ct); }
    public Task<MembershipInvitation?> LockInvitationAsync(Guid id,Guid? tenant,Guid? company,CancellationToken ct) { Locks.Add(("invitation",id,tenant)); if(tenant==null && company==null) throw new InvalidOperationException("Invitation requires scope"); return store.FindAsync<MembershipInvitation>(i=>i.InvitationId==id && (tenant==null || i.TenantId==tenant) && (company==null || i.CompanyId==company),ct); }
    private static MembershipPage<T> Page<T>(IEnumerable<T> rows,int page,int size) { var all=rows.ToArray(); return new(all.Skip((page-1)*size).Take(size).ToArray(),page,size,all.Length); }
    public async Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenant,Guid? company,MembershipInvitationStatus? status,int page,int size,DateTimeOffset now,CancellationToken ct, string? search = null)
    {
        if(tenant==null && company==null) throw new InvalidOperationException("Invitation requires scope");
        var rows=await store.ListAsync<MembershipInvitation>(i=>(tenant==null || i.TenantId==tenant) && (company==null || i.CompanyId==company),ct);
        if(!string.IsNullOrWhiteSpace(search)) rows=rows.Where(i=>store.Rows<Company>().Any(c=>c.CompanyId==i.CompanyId && (c.DisplayName.Contains(search) || c.LegalName.Contains(search)))).ToArray();
        return Page(rows.Where(i=>status==null || MembershipInvitationRules.EffectiveStatus(i,now)==status).OrderByDescending(i=>i.CreatedAt).ThenBy(i=>i.InvitationId.ToString("D"),StringComparer.Ordinal),page,size);
    }
    public Task<MembershipPage<Membership>> MembersAsync(Guid tenantId, MembershipStatus? status, DateTimeOffset? endsBefore, string? search, int page, int size, CancellationToken ct) =>
        Task.FromResult(Page(store.Rows<Membership>().Where(m => m.TenantId == tenantId && (status == null || m.Status == status) &&
            (endsBefore == null || m.EndsAt <= endsBefore) && (string.IsNullOrWhiteSpace(search) || store.Rows<Company>().Any(c => c.CompanyId == m.CompanyId && (c.DisplayName.Contains(search) || c.LegalName.Contains(search)))))
            .OrderByDescending(m => m.CreatedAt).ThenBy(m => m.MembershipId), page, size));
    public async Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenant,ActiveStatus? status,int page,int size,CancellationToken ct, string? search = null, string? billingCycle = null) => Page((await store.ListAsync<MembershipPackage>(p=>p.TenantId==tenant && (status==null || p.Status==status) && (billingCycle == null || p.BillingCycle == billingCycle) && (string.IsNullOrWhiteSpace(search) || p.Name.Contains(search) || p.Code.Contains(search)),ct)).OrderBy(p=>p.Code).ThenBy(p=>p.PackageId.ToString("D"),StringComparer.Ordinal),page,size);
    public async Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenant,MembershipApplicationStatus? status,string? search,int page,int size,DateTimeOffset now,CancellationToken ct)
    {
        var companies=store.Rows<Company>().Where(c=>string.IsNullOrWhiteSpace(search) || c.TaxId==search.Trim() || c.LegalName.Contains(search) || c.DisplayName.Contains(search)).Select(c=>c.CompanyId).ToArray();
        var rows=await store.ListAsync<MembershipApplication>(a=>a.TenantId==tenant && (status==null || (status==MembershipApplicationStatus.SUBMITTED ? a.Status==status && !(a.ExpiresAt<=now) : status==MembershipApplicationStatus.EXPIRED ? a.Status==status || a.Status==MembershipApplicationStatus.SUBMITTED && a.ExpiresAt<=now : a.Status==status)) && (string.IsNullOrWhiteSpace(search) || companies.Contains(a.CompanyId)),ct);
        return Page(rows.OrderByDescending(a=>a.CreatedAt).ThenBy(a=>a.ApplicationId.ToString("D"),StringComparer.Ordinal),page,size);
    }
}
public sealed class FakePlatformQuota : IPlatformMembershipQuota
{
    public decimal? Members { get; set; } = 100;
    public bool Assistant { get; set; } = true;
    public Exception? Failure { get; set; }
    public List<(string Kind,Guid Tenant)> Calls { get; } = [];
    public Task<decimal?> LimitAsync(Guid tenant,CancellationToken ct) { Calls.Add(("members",tenant)); if(Failure is not null) throw Failure; return Task.FromResult(Members); }
    public Task<bool> AiAssistantEnabledAsync(Guid tenant,CancellationToken ct) { Calls.Add(("assistant",tenant)); if(Failure is not null) throw Failure; return Task.FromResult(Assistant); }
}
