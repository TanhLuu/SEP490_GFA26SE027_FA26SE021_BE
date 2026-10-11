using System.Data;
using System.Security.Cryptography;
using System.Text;
using BizConnect.PlatformTenant.Application.Insights;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.PlatformTenant.Infrastructure.Persistence;
public sealed class InsightsReader(PlatformTenantDbContext db):IInsightsReader {
 private const string Producer="platform-tenant-service";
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
  void Add(string code,decimal value,string dimension="NONE",Guid? id=null,string? label=null)=>rows.Add(new(Producer,code,tenant,dimension,id,label,value,start,end,captured));
  if(current){
   Add("TENANTS_TOTAL",await db.Tenants.CountAsync(x=>tenant==null||x.TenantId==tenant,ct));
   Add("TENANTS_ACTIVE",await db.Tenants.CountAsync(x=>(tenant==null||x.TenantId==tenant)&&x.Status==BizConnect.PlatformTenant.Domain.Enums.TenantStatus.ACTIVE,ct));
   Add("SUBSCRIPTIONS_ACTIVE",await db.TenantSubscriptions.CountAsync(x=>(tenant==null||x.TenantId==tenant)&&x.Status==BizConnect.PlatformTenant.Domain.Enums.TenantSubscriptionStatus.ACTIVE&&x.StartsAt<=captured&&x.EndsAt>captured,ct));
  }
  await tx.CommitAsync(ct);return rows;
 }
 public async Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct){
  if(size is <1 or >100||tenant==Guid.Empty||after==Guid.Empty)throw new ArgumentException("Invalid evidence page.");
  if(channel!="tenant-history")throw new ArgumentException("Unsupported evidence channel.");
  var source=await db.TenantStatusHistory.AsNoTracking().Where(h=>(tenant==null||h.TenantId==tenant)&&(after==null||h.HistoryId.CompareTo(after.Value)>0)).OrderBy(h=>h.HistoryId).Select(h=>new{h.HistoryId,h.TenantId,h.ToStatus,h.ChangedAt,h.ChangedByAccountId}).Take(size+1).ToArrayAsync(ct);
  return Page(source.Select(h=>(h.HistoryId,Evidence(channel,h.HistoryId,h.TenantId,"ADMIN","Tenant_"+h.ToStatus,"Tenant",h.TenantId,h.ChangedAt,h.ChangedByAccountId))).ToArray(),size);
 }
}
