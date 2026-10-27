using BizConnect.CommunityEvent.Domain;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using BizConnect.CommunityEvent.Application.Insights;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.CommunityEvent.Infrastructure.Persistence;
public sealed class InsightsReader(CommunityEventDbContext db):IInsightsReader {
 private const string Producer="community-event-service";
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
  Add("EVENT_CREATED",await db.Events.CountAsync(x=>x.TenantId==tenant&&x.CreatedAt>=start&&x.CreatedAt<end,ct));
  Add("ATTENDANCE_RECORDED",await (from a in db.Attendances join e in db.Events on a.EventId equals e.EventId where e.TenantId==tenant&&a.CheckedInAt>=start&&a.CheckedInAt<end select a.AttendanceId).CountAsync(ct));
  Add("SURVEY_RESPONSES",await (from r in db.SurveyResponses join s in db.Surveys on r.SurveyId equals s.SurveyId where s.TenantId==tenant&&r.SubmittedAt>=start&&r.SubmittedAt<end select r.ResponseId).CountAsync(ct));
  if(current){Add("EVENT_TOTAL",await db.Events.CountAsync(x=>x.TenantId==tenant,ct));Add("REGISTRATION_CONFIRMED",await (from r in db.EventRegistrations join e in db.Events on r.EventId equals e.EventId where e.TenantId==tenant&&r.Status==EventRegistrationStatus.CONFIRMED select r.RegistrationId).CountAsync(ct));Add("CONTENT_PUBLISHED",await db.Articles.CountAsync(x=>x.TenantId==tenant&&x.Status==ArticleStatus.PUBLISHED,ct));}
  await tx.CommitAsync(ct);return rows;
 }
 public async Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct){
  if(size is <1 or >100||tenant==Guid.Empty||after==Guid.Empty)throw new ArgumentException("Invalid evidence page.");
  if(tenant is null)throw new ArgumentException("Tenant scope required.");
  if(channel=="event-created"){
   var source=await db.Events.AsNoTracking().Where(x=>x.TenantId==tenant&&(after==null||x.EventId.CompareTo(after.Value)>0)).OrderBy(x=>x.EventId).Select(x=>new{x.EventId,x.CreatedAt,x.CreatedByAccountId}).Take(size+1).ToArrayAsync(ct);
   return Page(source.Select(x=>(x.EventId,Evidence(channel,x.EventId,tenant,"BUSINESS","EventCreated","Event",x.EventId,x.CreatedAt,x.CreatedByAccountId))).ToArray(),size);
  }
  if(channel=="attendance"){
   var source=await (from a in db.Attendances.AsNoTracking() join e in db.Events on a.EventId equals e.EventId where e.TenantId==tenant&&(after==null||a.AttendanceId.CompareTo(after.Value)>0) orderby a.AttendanceId select new{a.AttendanceId,a.EventId,a.CheckedInAt,a.CheckedInByAccountId}).Take(size+1).ToArrayAsync(ct);
   return Page(source.Select(x=>(x.AttendanceId,Evidence(channel,x.AttendanceId,tenant,"BUSINESS","AttendanceRecorded","Event",x.EventId,x.CheckedInAt,x.CheckedInByAccountId))).ToArray(),size);
  }
  throw new ArgumentException("Unsupported evidence channel.");
 }
}
