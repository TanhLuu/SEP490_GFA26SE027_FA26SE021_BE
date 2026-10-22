using System.Data;
using BizConnect.CompanyMembership.Application.Insights;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence;
// Membership standing informs renewal and eligibility, never activity points.
// Association data: read in the association's scope (its schema when storage is isolated).
public sealed class EngagementSignalReader(CompanyMembershipDbContext db,TenantFanOut? associations=null):IEngagementSignalReader,IEngagementMemberReader {
 public async Task<EngagementSignals> ReadAsync(ReadEngagementSignals r,CancellationToken ct){
  using var association=TenantData.ForTenant(r.Tenant);
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
  var captured=await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
  var member=await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==r.Tenant&&x.CompanyId==r.Company,ct);
  var memberId=member?.MembershipId;
  var terms=await db.MembershipPackageSubscriptions.AsNoTracking().Where(x=>x.MembershipId==memberId&&x.Status=="PAID").ToArrayAsync(ct);
  // Preserve eligibility that existed in the assessment window even after the term has expired.
  var overlapping=terms.Where(x=>EngagementMembershipFacts.Overlaps(x,r.Start,r.End)).ToArray();
  if(overlapping.Length>64)throw new BizConnect.CompanyMembership.Application.Business.BusinessException(503,"ENGAGEMENT_MEMBERSHIP_PERIOD_LIMIT");
  var versionIds=overlapping.Select(x=>x.PackageVersionId).Distinct().ToArray();
  var versions=await db.MembershipPackageVersions.AsNoTracking().Where(x=>versionIds.Contains(x.PackageVersionId)).Select(x=>new{x.PackageVersionId,x.PackageId}).ToDictionaryAsync(x=>x.PackageVersionId,ct);
  var periods=overlapping.Select(t=>new EngagementMembershipPeriod(t.StartsAt!.Value<r.Start?r.Start:t.StartsAt.Value,
   t.EndsAt!.Value>r.End?r.End:t.EndsAt.Value,versions[t.PackageVersionId].PackageId)).ToArray();
  var definitions=await db.MembershipBenefitDefinitions.AsNoTracking().Where(x=>x.Code=="B2B_ACTIVE_BUSINESS_NEED").ToArrayAsync(ct);
  var offers=await db.MembershipPackageVersionBenefits.AsNoTracking().Where(x=>versionIds.Contains(x.PackageVersionId)).ToArrayAsync(ct);
  bool Included(string code)=>definitions.SingleOrDefault(x=>x.Code==code) is {} definition&&overlapping.Any(t=>
   EngagementMembershipFacts.Includes(definition,offers.SingleOrDefault(x=>x.PackageVersionId==t.PackageVersionId&&x.BenefitCode==code)));
  // An incoming connection can be accepted even when the outgoing request quota is zero.
  var availability=new Dictionary<string,bool>(StringComparer.Ordinal){
   ["EVENTS_ATTENDED"]=overlapping.Length>0,["COMMUNITY_PARTICIPATIONS"]=overlapping.Length>0,
   ["B2B_POSTS_PUBLISHED"]=Included("B2B_ACTIVE_BUSINESS_NEED"),["B2B_CONNECTIONS_MADE"]=overlapping.Length>0
  };
  var renewal=EngagementMembershipFacts.Renewal(terms,captured,r.ExpiringWithinDays);
  await tx.CommitAsync(ct);
  return new(r.Tenant,r.Company,r.Start,r.End,captured,new Dictionary<string,decimal>(),memberId,availability,renewal,periods);
 }
 public async Task<EngagementMemberPage> ActiveAsync(Guid? tenant,Guid? after,int size,CancellationToken ct){
  if(tenant is {} one){using(TenantData.ForTenant(one))return await PageAsync(tenant,after,size,ct);}
  if(associations is not {Isolated:true})return await PageAsync(null,after,size,ct);
  // Every association: each schema's next page by membership id, merged in the same (uuid = canonical text) order.
  // A row a schema did not return follows `size` rows of that schema, so it can never be in this merged page.
  var pages=await associations.CollectAsync(async token=>new[]{await PageAsync(null,after,size,token)}.AsEnumerable(),ct);
  var rows=pages.SelectMany(p=>p.Items).OrderBy(x=>x.MembershipId.ToString("D"),StringComparer.Ordinal).ToList();
  var more=rows.Count>size||pages.Any(p=>p.Next is not null);
  return new(rows.Take(size).ToArray(),more&&rows.Count>0?rows[Math.Min(size,rows.Count)-1].MembershipId:null);
 }
 private async Task<EngagementMemberPage> PageAsync(Guid? tenant,Guid? after,int size,CancellationToken ct){
  var now=DateTimeOffset.UtcNow;
  var rows=await db.Memberships.AsNoTracking().Where(EngagementMembershipFacts.AssessmentCandidate)
   .Where(x=>(tenant==null||x.TenantId==tenant)&&(after==null||x.MembershipId.CompareTo(after.Value)>0)&&
    db.MembershipPackageSubscriptions.Any(term=>term.MembershipId==x.MembershipId&&term.Status=="PAID"&&term.StartsAt<=now&&term.EndsAt!=null))
   .OrderBy(x=>x.MembershipId).Take(size+1).Select(x=>new EngagementMember(x.TenantId,x.CompanyId,x.MembershipId)).ToListAsync(ct);
  return new(rows.Take(size).ToArray(),rows.Count>size?rows[size-1].MembershipId:null);
 }
}
