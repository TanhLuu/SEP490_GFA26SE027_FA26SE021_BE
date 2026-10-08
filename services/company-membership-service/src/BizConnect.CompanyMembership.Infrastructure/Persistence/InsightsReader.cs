using System.Data;
using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Application.Insights;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence;
public sealed class InsightsReader(CompanyMembershipDbContext db):IInsightsReader {
 public async Task<MembershipActivity?> EngagementAsync(Guid tenant,Guid company,CancellationToken ct){
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
  var captured=await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
  var member=await db.Memberships.AsNoTracking().SingleOrDefaultAsync(x=>x.TenantId==tenant&&x.CompanyId==company,ct);
  var result=member is null?null:new MembershipActivity(tenant,company,member.MembershipId,
   member.Status==BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.ACTIVE&&(member.StartsAt==null||member.StartsAt<=captured)&&(member.EndsAt==null||captured<member.EndsAt),captured);
  await tx.CommitAsync(ct);return result;
 }
 private const string Producer="company-membership-service";
 private static Guid EvidenceId(string channel,Guid source,Guid? tenant)=>new(SHA256.HashData(Encoding.UTF8.GetBytes($"{Producer}:{channel}:{source:D}:{tenant}" )).AsSpan(0,16));
 private static DateTimeOffset Micro(DateTimeOffset value)=>new(value.UtcTicks/10*10,TimeSpan.Zero);
 private static InsightEvidence Evidence(string channel,Guid source,Guid? tenant,string category,string action,string resource,Guid resourceId,DateTimeOffset at,Guid? actor=null)=>new(EvidenceId(channel,source,tenant),Producer,$"{Producer}.{channel}.v1",1,tenant,category,action,resource,resourceId,"SUCCESS",actor,null,at);
 // Cursor is the ORIGINAL owner UUID, never a timestamp/lookback. A full bounded
 // scan is replayed each operator cycle; late commits are picked up next cycle.
 private static InsightEvidencePage Page(IReadOnlyList<(Guid Source,InsightEvidence Value)> rows,int size)=>new(rows.Take(size).Select(x=>x.Value).ToArray(),rows.Count>size?rows[size-1].Source:null);
 public async Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct){
  if(start.Offset!=TimeSpan.Zero||end.Offset!=TimeSpan.Zero||start.TimeOfDay!=TimeSpan.Zero||end-start!=TimeSpan.FromDays(1))throw new ArgumentException("Invalid day.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
  var captured=await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
  var current=start<=captured && captured<end;
  var rows=new List<InsightMetric>();
  void Add(string code,decimal value,string? currency=null,string dimension="NONE",Guid? id=null,string? label=null)=>rows.Add(new(Producer,code,tenant,dimension,id,label,value,currency,start,end,captured));
  if(tenant is null)throw new ArgumentException("Tenant scope required.");
  var memberships=db.Memberships.AsNoTracking().Where(x=>x.TenantId==tenant);
  Add("MEMBERSHIP_CREATED",await memberships.CountAsync(x=>x.CreatedAt>=start&&x.CreatedAt<end,ct));
  if(current){
   Add("MEMBERSHIP_ACTIVE",await memberships.CountAsync(x=>x.Status==BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.ACTIVE,ct));
   Add("MEMBERSHIP_SUSPENDED",await memberships.CountAsync(x=>x.Status==BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.SUSPENDED,ct));
   var tiers=await (from m in memberships join t in db.MembershipTiers on m.TierId equals t.TierId where m.Status==BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.ACTIVE group m by new{m.TierId,t.Name} into g select new {g.Key.TierId,g.Key.Name,Count=g.Count()}).OrderBy(x=>x.TierId).Take(101).ToArrayAsync(ct);
   if(tiers.Length>100)throw new InvalidOperationException("Dimension limit exceeded.");
   foreach(var tier in tiers)Add("MEMBERSHIP_ACTIVE",tier.Count,null,"TIER",tier.TierId,tier.Name);
  }
  await tx.CommitAsync(ct);return rows;
 }
 public async Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct){
  if(size is <1 or >100||tenant==Guid.Empty||after==Guid.Empty)throw new ArgumentException("Invalid evidence page.");
  if(tenant is null||channel!="membership-history")throw new ArgumentException("Unsupported evidence channel.");
  var source=await (from h in db.MembershipHistories.AsNoTracking() join m in db.Memberships on h.MembershipId equals m.MembershipId where m.TenantId==tenant&&(after==null||h.HistoryId.CompareTo(after.Value)>0) orderby h.HistoryId select new{h.HistoryId,h.MembershipId,h.EventType,h.OccurredAt,h.ChangedByAccountId}).Take(size+1).ToArrayAsync(ct);
  return Page(source.Select(h=>(h.HistoryId,Evidence(channel,h.HistoryId,tenant,"BUSINESS",h.EventType,"Membership",h.MembershipId,h.OccurredAt,h.ChangedByAccountId))).ToArray(),size);
 }
}
