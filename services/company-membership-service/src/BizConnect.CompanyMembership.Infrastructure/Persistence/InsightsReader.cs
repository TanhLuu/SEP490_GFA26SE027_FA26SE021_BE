using System.Data;
using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Application.Insights;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.CompanyMembership.Infrastructure.Persistence;
public sealed class InsightsReader(CompanyMembershipDbContext db):IInsightsReader {
 private const string Producer="company-membership-service";
 private static Guid EvidenceId(string channel,Guid source,Guid? tenant)=>new(SHA256.HashData(Encoding.UTF8.GetBytes($"{Producer}:{channel}:{source:D}:{tenant}" )).AsSpan(0,16));
 private static InsightEvidence Evidence(string channel,Guid source,Guid? tenant,string category,string action,string resource,Guid resourceId,DateTimeOffset at,Guid? actor=null)=>new(EvidenceId(channel,source,tenant),Producer,$"{Producer}.{channel}.v1",1,tenant,category,action,resource,resourceId,"SUCCESS",actor,null,at);
 // Cursor is the ORIGINAL owner UUID, never a timestamp/lookback. A full bounded
 // scan is replayed each operator cycle; late commits are picked up next cycle.
 private static InsightEvidencePage Page(IReadOnlyList<(Guid Source,InsightEvidence Value)> rows,int size)=>new(rows.Take(size).Select(x=>x.Value).ToArray(),rows.Count>size?rows[size-1].Source:null);
 public async Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct){
  if(start.Offset!=TimeSpan.Zero||end.Offset!=TimeSpan.Zero||!BizConnect.Time.VietnamTime.IsDayStart(start)||end-start!=TimeSpan.FromDays(1))throw new ArgumentException("Invalid day.");
  await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead,ct);
  var captured=await db.Database.SqlQueryRaw<DateTimeOffset>("SELECT transaction_timestamp() AS \"Value\"").SingleAsync(ct);
  var current=start<=captured && captured<end;
  var rows=new List<InsightMetric>();
  void Add(string code,decimal value,string dimension="NONE",Guid? id=null,string? label=null)=>rows.Add(new(Producer,code,tenant,dimension,id,label,value,start,end,captured));
  if(tenant is null)throw new ArgumentException("Tenant scope required.");
  var memberships=db.Memberships.AsNoTracking().Where(x=>x.TenantId==tenant);
  Add("MEMBERSHIP_CREATED",await memberships.CountAsync(x=>x.CreatedAt>=start&&x.CreatedAt<end,ct));
  if(current){
   Add("MEMBERSHIP_ACTIVE",await memberships.CountAsync(x=>x.Status==BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.ACTIVE,ct));
   Add("MEMBERSHIP_SUSPENDED",await memberships.CountAsync(x=>x.Status==BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.SUSPENDED,ct));
   var packages=await (from m in memberships join t in db.MembershipPackages on m.PackageId equals t.PackageId where m.Status==BizConnect.CompanyMembership.Domain.Enums.MembershipStatus.ACTIVE group m by new{m.PackageId,t.Name} into g select new {g.Key.PackageId,g.Key.Name,Count=g.Count()}).OrderBy(x=>x.PackageId).Take(101).ToArrayAsync(ct);
   if(packages.Length>100)throw new InvalidOperationException("Dimension limit exceeded.");
   foreach(var package in packages)Add("MEMBERSHIP_ACTIVE",package.Count,"PACKAGE",package.PackageId,package.Name);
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
