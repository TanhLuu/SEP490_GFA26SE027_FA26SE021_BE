using BizConnect.CompanyMembership.Application.Features.B2B;
using BizConnect.CompanyMembership.Application.Features.Community;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.AiContext;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.UnitTests.Common;
public sealed class FakeProjections(FakeCompanyStore store) : IB2BSnapshotStore, ICommunityLookupReader, ICommunityParticipantDirectory, IAiMembershipSnapshotSource, IAiMembershipProjectionClient, ICompanyOwnerLookup
{
    public List<(Guid Tenant,int Page,int Size)> Pages { get; } = [];
    public List<AiMembershipSnapshot> Sent { get; } = [];
    public List<(Guid Tenant,IReadOnlyList<Guid> Companies)> OwnerCalls { get; } = [];
    public Dictionary<Guid,CompanyOwnerRecipient> Owners { get; } = [];
    public Guid[]? EligibilityResult { get; set; }
    public Exception? SendFailure { get; set; }
    private IEnumerable<Membership> Active(Guid tenant) => store.Rows<Membership>().Where(m=>m.TenantId==tenant && m.Status==MembershipStatus.ACTIVE && (m.EndsAt==null || m.EndsAt>DateTimeOffset.UtcNow) && store.Rows<Company>().Any(c=>c.CompanyId==m.CompanyId && c.Status==CompanyStatus.ACTIVE));
    public Task<T> ReadAsync<T>(Guid? company,Guid? after,int? size,Func<B2BSnapshotBatch,T> select,CancellationToken ct)
    {
        var rows=store.Rows<Company>().Where(c=>company is not null ? c.CompanyId==company : after is null || StringComparer.Ordinal.Compare(c.CompanyId.ToString("D"),after.Value.ToString("D"))>0).OrderBy(c=>c.CompanyId.ToString("D"),StringComparer.Ordinal).Take(size ?? int.MaxValue).ToArray(); var ids=rows.Select(c=>c.CompanyId).ToArray();
        var industries=(from l in store.Rows<CompanyIndustry>() join i in store.Rows<Industry>() on l.IndustryId equals i.IndustryId where ids.Contains(l.CompanyId) orderby l.CompanyId,i.IndustryId select new B2BIndustryLink(l.CompanyId,new B2BIndustry(i.IndustryId,i.Name))).Take(10001).ToArray();
        return Task.FromResult(select(new(rows,industries,store.Rows<Membership>().Where(m=>ids.Contains(m.CompanyId)).OrderBy(m=>m.CompanyId).ThenBy(m=>m.MembershipId).Take(100001).ToArray())));
    }
    public Task<TargetValidationResult> ValidateAsync(Guid tenant,IReadOnlyList<TypedTarget> targets,CancellationToken ct) => Task.FromResult(new TargetValidationResult(tenant,targets.Select(t=>new TargetValidation(t.Type,t.Id,t.Type=="MEMBERSHIP_PACKAGE" ? store.Rows<MembershipPackage>().Any(p=>p.TenantId==tenant && p.PackageId==t.Id) : Active(tenant).Any(m=>m.CompanyId==t.Id))).ToArray()));
    public Task<T> ContextAsync<T>(Guid tenant,Guid company,Func<bool,Membership?,T> project,CancellationToken ct) => Task.FromResult(project(store.Rows<Company>().Any(c=>c.CompanyId==company && c.Status==CompanyStatus.ACTIVE),store.Rows<Membership>().SingleOrDefault(m=>m.TenantId==tenant && m.CompanyId==company)));
    public Task<T> EligibilityAsync<T>(Guid tenant,Func<Guid[],T> select,CancellationToken ct) => Task.FromResult(select(EligibilityResult ?? Active(tenant).OrderBy(m=>m.MembershipId).Take(10001).Select(m=>m.MembershipId).ToArray()));
    public Task<IReadOnlyList<Guid>> ActiveMemberCompaniesAsync(Guid tenant,Guid? after,int skip,int take,CancellationToken ct,IReadOnlyList<Guid>? packages=null,int? expiringWithinDays=null) => Task.FromResult<IReadOnlyList<Guid>>(Active(tenant).Where(m=>after is null || StringComparer.Ordinal.Compare(m.CompanyId.ToString("D"),after.Value.ToString("D"))>0).Where(m=>packages is null || packages.Count==0 || m.PackageId is {} id && packages.Contains(id)).Where(m=>expiringWithinDays is null || m.EndsAt is {} end && end<=ExpiringNow.AddDays(expiringWithinDays.Value)).OrderBy(m=>m.CompanyId.ToString("D"),StringComparer.Ordinal).Skip(skip).Take(take).Select(m=>m.CompanyId).ToArray());
    public DateTimeOffset ExpiringNow { get; set; } = DateTimeOffset.UtcNow;
    public Task<IReadOnlyList<ParticipantCompany>> ReadAsync(Guid tenant,ParticipantDirectoryRequest request,CancellationToken ct)
    {
        var members=request.MembershipIds ?? []; var ids=request.CompanyIds ?? [];
        var rows=from c in store.Rows<Company>() join m in store.Rows<Membership>().Where(m=>m.TenantId==tenant) on c.CompanyId equals m.CompanyId into memberships from m in memberships.DefaultIfEmpty() where ids.Contains(c.CompanyId) || m!=null && members.Contains(m.MembershipId) select new ParticipantCompany(m?.MembershipId,c.CompanyId,c.DisplayName=="" ? c.LegalName : c.DisplayName);
        return Task.FromResult<IReadOnlyList<ParticipantCompany>>(rows.ToArray());
    }
    public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenant,IReadOnlyList<Guid> companies,CancellationToken ct) { OwnerCalls.Add((tenant,companies)); return Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>(companies.Where(Owners.ContainsKey).Select(c=>Owners[c]).ToArray()); }
    public Task<IReadOnlyList<Guid>> AssociationAdminsAsync(Guid tenant,CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([TestData.AccountId]);
    public Task<IReadOnlyList<AiMembershipSnapshot>> PageAsync(Guid tenant,int page,int size,Func<Membership,Company,bool> eligible,Func<Guid,Company,Membership,bool,IReadOnlyList<string>,AiMembershipSnapshot> project,CancellationToken ct)
    {
        Pages.Add((tenant,page,size)); var result=new List<AiMembershipSnapshot>();
        foreach(var member in store.Rows<Membership>().Where(m=>m.TenantId==tenant).OrderBy(m=>m.MembershipId).Skip((page-1)*size).Take(size))
        {
            var company=store.Rows<Company>().Single(c=>c.CompanyId==member.CompanyId); var active=eligible(member,company);
            var industries=active ? (from l in store.Rows<CompanyIndustry>() join i in store.Rows<Industry>() on l.IndustryId equals i.IndustryId where l.CompanyId==company.CompanyId && i.Status==ActiveStatus.ACTIVE orderby i.Code select i.Code).Take(20).ToArray() : [];
            result.Add(project(tenant,company,member,active,industries));
        }
        return Task.FromResult<IReadOnlyList<AiMembershipSnapshot>>(result);
    }
    public Task SendAsync(AiMembershipSnapshot snapshot,CancellationToken ct) { if(SendFailure is not null) throw SendFailure; Sent.Add(snapshot); return Task.CompletedTask; }
}
