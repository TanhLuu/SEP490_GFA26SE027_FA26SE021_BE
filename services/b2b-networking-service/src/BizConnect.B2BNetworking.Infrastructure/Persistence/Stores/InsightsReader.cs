using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using BizConnect.B2BNetworking.Application.Features.Insights;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
public sealed class InsightsReader(B2BNetworkingDbContext db):IInsightsReader {
 private const string Producer="b2b-networking-service";
 private static Guid EvidenceId(string channel,Guid source,Guid? tenant)=>new(SHA256.HashData(Encoding.UTF8.GetBytes($"{Producer}:{channel}:{source:D}:{tenant}" )).AsSpan(0,16));
 private static InsightEvidence Evidence(string channel,Guid source,Guid? tenant,string category,string action,string resource,Guid? resourceId,DateTimeOffset at,Guid? actor=null)=>new(EvidenceId(channel,source,tenant),Producer,$"{Producer}.{channel}.v1",1,tenant,category,action,resource,resourceId,"SUCCESS",actor,null,at);
 // Cursor is the ORIGINAL owner UUID, never a timestamp/lookback. A full bounded
 // scan is replayed each operator cycle; late commits are picked up next cycle.
 private static InsightEvidencePage Page(IReadOnlyList<(Guid Source,InsightEvidence Value)> rows,int size)=>new(rows.Take(size).Select(x=>x.Value).ToArray(),rows.Count>size?rows[size-1].Source:null);
 public async Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct){
  if(size is <1 or >100||tenant==Guid.Empty||after==Guid.Empty)throw new ArgumentException("Invalid evidence page.");
  // Administrative changes: platform catalogue rows (no tenant) for the platform scope.
  if(channel=="admin-history"){
   var source=await db.AdminActivities.AsNoTracking().Where(x=>x.TenantId==tenant&&(after==null||x.AdminActivityId.CompareTo(after.Value)>0)).OrderBy(x=>x.AdminActivityId).Take(size+1).ToArrayAsync(ct);
   return Page(source.Select(x=>(x.AdminActivityId,Evidence(channel,x.AdminActivityId,tenant,"ADMIN",x.Action,x.ResourceType,x.ResourceId,x.OccurredAt,x.ActorAccountId))).ToArray(),size);
  }
  if(tenant is null)throw new ArgumentException("Tenant scope required.");
  if(channel=="connection-history"){
   var source=await db.ConnectionHistories.AsNoTracking().Where(h=>h.FromStatus!=ConnectionStatus.BLOCKED&&h.ToStatus!=ConnectionStatus.BLOCKED&&db.ConnectionContexts.Any(c=>c.ConnectionId==h.ConnectionId&&c.TenantId==tenant&&c.CreatedAt<=h.OccurredAt)&&(after==null||h.ConnectionHistoryId.CompareTo(after.Value)>0)).OrderBy(h=>h.ConnectionHistoryId).Select(h=>new{h.ConnectionHistoryId,h.ConnectionId,h.ToStatus,h.ChangedByAccountId,h.OccurredAt}).Take(size+1).ToArrayAsync(ct);
   return Page(source.Select(h=>(h.ConnectionHistoryId,Evidence(channel,h.ConnectionHistoryId,tenant,"BUSINESS","Connection_"+h.ToStatus,"Connection",h.ConnectionId,h.OccurredAt,h.ChangedByAccountId))).ToArray(),size);
  }
  if(channel=="meeting-history"){
   var source=await (from h in db.MeetingHistories.AsNoTracking() join m in db.Meetings on h.MeetingId equals m.MeetingId where db.ConnectionContexts.Any(c=>c.ConnectionId==m.ConnectionId&&c.TenantId==tenant&&c.CreatedAt<=h.OccurredAt)&&(after==null||h.MeetingHistoryId.CompareTo(after.Value)>0) orderby h.MeetingHistoryId select new{h.MeetingHistoryId,h.MeetingId,h.EventType,h.ChangedByAccountId,h.OccurredAt}).Take(size+1).ToArrayAsync(ct);
   return Page(source.Select(h=>(h.MeetingHistoryId,Evidence(channel,h.MeetingHistoryId,tenant,"BUSINESS","Meeting_"+h.EventType,"Meeting",h.MeetingId,h.OccurredAt,h.ChangedByAccountId))).ToArray(),size);
  }
  throw new ArgumentException("Unsupported evidence channel.");
 }
}
