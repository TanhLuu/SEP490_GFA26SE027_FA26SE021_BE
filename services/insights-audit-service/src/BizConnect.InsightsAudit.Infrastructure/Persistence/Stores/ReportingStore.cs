using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Application.Features.Exports;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.Reports;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using BizConnect.InsightsAudit.Infrastructure.External;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;
public sealed class ReportingStore(InsightsAuditDbContext db,IExportFiles files,TimeProvider clock,IConfiguration config,ILogger<ReportingStore>? logger = null, ICurrentActor? currentActor = null) : IAuditStore, IReportStore, IExportStore, IEngagementRiskStore
{
    private string? OriginIp(Guid actor) => currentActor?.AccountId == actor
        ? ReportingRules.NormalizeIpAddress(currentActor.IpAddress) : null;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues:false) } };
    private static DateTimeOffset Micro(DateTimeOffset value)=>new(value.UtcTicks / 10 * 10,TimeSpan.Zero);
    private DateTimeOffset Now=>Micro(clock.GetUtcNow());
    private int ConfigInt(string key,int fallback,int min,int max)
    {var raw=config[key];if(raw is null)return fallback;ReportingRules.Require(int.TryParse(raw,out var value)&&value>=min&&value<=max,"EXPORT_CONFIGURATION_INVALID",503);return value;}
    private static long LockId(string value)=>BitConverter.ToInt64(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)),0);
    private Task LockAsync(string value,CancellationToken ct)=>db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockId(value)})",ct);
    public async Task SeedCatalogAsync(CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await LockAsync("fixed-metric-catalog",ct);
        foreach(var definition in ReportingCatalog.Definitions){
            var id=ReportingRules.StableId("metric:"+definition.Code);
            if(!await db.MetricDefinitions.AnyAsync(x=>x.MetricDefinitionId==id,ct))
                db.MetricDefinitions.Add(new(){MetricDefinitionId=id,Code=definition.Code,Unit=definition.Unit,Description=definition.Semantics});
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<bool> IngestAsync(OwnerEvidence e,CancellationToken ct)
    {
        ReportingRules.Require(e.EventId!=Guid.Empty && e.PayloadVersion==1 && e.OccurredAt.Offset==TimeSpan.Zero && e.OccurredAt<=Now.AddSeconds(30),"INVALID_EVIDENCE");
        ReportingRules.Require(new[]{"iam-service","platform-tenant-service","company-membership-service","community-event-service","b2b-networking-service","billing-payment-service","notification-service"}.Contains(e.Producer),"INVALID_PRODUCER");
        ReportingRules.Require(Enum.TryParse<AuditCategory>(e.Category, out var category) && Enum.IsDefined(category) && category.ToString() == e.Category);
        ReportingRules.Require(e.Result is "SUCCESS" or "FAILURE" or "DENIED");
        ReportingRules.Require(new[]{e.EventType,e.Action,e.ResourceType}.All(x=>Regex.IsMatch(x,@"^[A-Za-z][A-Za-z0-9_.:-]{0,199}$")),"INVALID_EVIDENCE");
        ReportingRules.Require(e.TenantId!=Guid.Empty && e.ResourceId!=Guid.Empty && e.ActorId!=Guid.Empty && e.CorrelationId!=Guid.Empty,"INVALID_EVIDENCE");
        e=e with{OccurredAt=Micro(e.OccurredAt), IpAddress=ReportingRules.NormalizeIpAddress(e.IpAddress)};
        // Store only the closed, typed envelope. No extensible metadata bag or raw JSON.
        var payload=JsonSerializer.Serialize(e,Json);
        await using var tx=await db.Database.BeginTransactionAsync(ct); await LockAsync("event:"+e.EventId,ct);
        var old=await db.Inbox.SingleOrDefaultAsync(x=>x.EventId==e.EventId,ct);
        if(old is not null) {
            ReportingRules.Require(JsonSerializer.Deserialize<OwnerEvidence>(old.Payload,Json)==e && old.ProducerService==e.Producer && old.EventType==e.EventType,"EVENT_REPLAY_CONFLICT",409);
            ReportingRules.Require(old.Status==InboxStatus.PROCESSED,"EVENT_NOT_PROCESSED",409);await tx.CommitAsync(ct);return false;
        }
        db.Inbox.Add(new(){EventId=e.EventId,EventType=e.EventType,ProducerService=e.Producer,AggregateType=e.ResourceType,AggregateId=e.ResourceId,PayloadVersion=e.PayloadVersion,Payload=payload,OccurredAt=e.OccurredAt,ReceivedAt=Now,ProcessedAt=Now,Status=InboxStatus.PROCESSED});
        db.AuditEvents.Add(new(){AuditEventId=e.EventId,TenantId=e.TenantId,Category=category,Action=e.Action,ActorType=e.ActorId is null?AuditActorType.SYSTEM:AuditActorType.ACCOUNT,ActorId=e.ActorId,ResourceType=e.ResourceType,ResourceId=e.ResourceId,Result=e.Result,CorrelationId=e.CorrelationId,OccurredAt=e.OccurredAt,IngestedAt=Now,IpAddress=e.IpAddress});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return true;
    }
    public async Task CaptureAsync(OwnerMetric value,CancellationToken ct)
    {
        var definition=ReportingCatalog.DefinitionFor(value.Code);
        ReportingRules.Require(value.Producer==definition.Producer,"METRIC_OWNER_MISMATCH",403);
        ReportingRules.Period(value.PeriodStart,value.PeriodEnd);
        ReportingRules.Require(value.CapturedAt.Offset==TimeSpan.Zero && value.CapturedAt<=Now.AddSeconds(30) && value.Value>=0);
        ReportingRules.Require(value.TenantId!=Guid.Empty && value.DimensionId!=Guid.Empty);
        ReportingRules.Require(Enum.TryParse<MetricDimensionType>(value.DimensionType, out var dimensionType) && Enum.IsDefined(dimensionType) && dimensionType.ToString() == value.DimensionType);
        ReportingRules.Require((dimensionType==MetricDimensionType.NONE)== (value.DimensionId is null));
        ReportingRules.Require(value.DimensionLabel is null || value.DimensionLabel.Length<=200);
        value=value with{CapturedAt=Micro(value.CapturedAt)};
        var metricId=ReportingRules.StableId("metric:"+value.Code);
        var snapshotId=ReportingRules.StableId(JsonSerializer.Serialize(new {metricId,value.TenantId,value.DimensionType,value.DimensionId,value.PeriodStart,value.PeriodEnd},Json));
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync("snapshot:"+snapshotId,ct);
        var row=await db.MetricSnapshots.SingleOrDefaultAsync(x=>x.MetricDefinitionId==metricId && x.TenantId==value.TenantId && x.DimensionType==dimensionType && x.DimensionId==value.DimensionId && x.PeriodStart==value.PeriodStart && x.PeriodEnd==value.PeriodEnd,ct);
        if(row is not null && row.CapturedAt>value.CapturedAt){await tx.CommitAsync(ct);return;}
        if(row is not null && row.CapturedAt==value.CapturedAt) {
            ReportingRules.Require(row.NumericValue==value.Value && row.DimensionLabel==value.DimensionLabel,"SNAPSHOT_REPLAY_CONFLICT",409);await tx.CommitAsync(ct);return;
        }
        if(!await db.MetricDefinitions.AnyAsync(x=>x.MetricDefinitionId==metricId,ct)){
            // Different dimensions can race while registering the shared definition.
            await LockAsync("definition:"+metricId,ct);
            if(!await db.MetricDefinitions.AnyAsync(x=>x.MetricDefinitionId==metricId,ct))db.MetricDefinitions.Add(new(){MetricDefinitionId=metricId,Code=value.Code,Unit=definition.Unit,Description=definition.Semantics});
        }
        if(row is null){row=new(){MetricSnapshotId=snapshotId,MetricDefinitionId=metricId,TenantId=value.TenantId,DimensionType=dimensionType,DimensionId=value.DimensionId,PeriodStart=value.PeriodStart,PeriodEnd=value.PeriodEnd};db.MetricSnapshots.Add(row);}
        row.NumericValue=value.Value;row.DimensionLabel=value.DimensionLabel;row.CapturedAt=value.CapturedAt;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    private IQueryable<AuditEvent> AuditQuery(Guid? tenant,AuditFilter f)
    {
        // A null scope is authorized platform oversight, including tenant-owned evidence.
        // Tenant callers always pass their explicit tenant after handler authorization.
        var query=db.AuditEvents.AsNoTracking().Where(x=>(tenant==null || x.TenantId==tenant) && x.OccurredAt>=f.Start && x.OccurredAt<f.End);
        // Older collector runs may have copied private B2B blocks. Keep the immutable
        // evidence internally, but exclude it from both audit pages and CSV exports.
        query=query.Where(x=>!(x.ResourceType=="Connection" && x.Action=="Connection_BLOCKED" &&
            db.Inbox.Any(i=>i.EventId==x.AuditEventId && i.ProducerService=="b2b-networking-service")));
        if(f.Category is not null){var category=Enum.Parse<AuditCategory>(f.Category);query=query.Where(x=>x.Category==category);}
        if(f.Action is not null)query=query.Where(x=>x.Action==f.Action);
        if(f.ResourceType is not null)query=query.Where(x=>x.ResourceType==f.ResourceType);
        if(f.ResourceId is not null)query=query.Where(x=>x.ResourceId==f.ResourceId);
        if(f.ActorId is not null)query=query.Where(x=>x.ActorId==f.ActorId);
        if(f.Result is not null)query=query.Where(x=>x.Result==f.Result);
        if(f.CorrelationId is not null)query=query.Where(x=>x.CorrelationId==f.CorrelationId);
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var text = f.Search.Trim().ToLowerInvariant();
            var identity = Guid.TryParse(text, out var parsed) ? (Guid?)parsed : null;
            var categories = Enum.GetValues<AuditCategory>().Where(c => c.ToString().Contains(text, StringComparison.OrdinalIgnoreCase)).ToArray();
            // Shared by paged reads and CSV jobs; apply before pagination and counting.
            query = query.Where(x => x.Action.ToLower().Contains(text) || x.ResourceType.ToLower().Contains(text) ||
                categories.Contains(x.Category) || x.Result.ToLower().Contains(text) ||
                (x.IpAddress != null && x.IpAddress.ToLower().Contains(text)) ||
                (identity != null && (x.AuditEventId == identity || x.ActorId == identity ||
                    x.ResourceId == identity || x.CorrelationId == identity)));
        }
        return query.OrderByDescending(x=>x.OccurredAt).ThenByDescending(x=>x.AuditEventId);
    }
    public async Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant,AuditFilter f,CancellationToken ct)
    {var query=AuditQuery(tenant,f);return new(await query.Skip((f.Page-1)*f.Size).Take(f.Size).ToArrayAsync(ct),f.Page,f.Size,await query.CountAsync(ct));}
    public async Task<ReportResult> ReportAsync(Guid tenant,string code,PeriodFilter period,CancellationToken ct)
    {
        ReportingCatalog.Validate(code,period);
        var codes=ReportingCatalog.Definitions.Where(x=>x.Family==code).Select(x=>x.Code).ToArray();
        async Task<IReadOnlyList<MetricRow>> Read(PeriodFilter p) {
            var rows=await (from s in db.MetricSnapshots.AsNoTracking() join d in db.MetricDefinitions.AsNoTracking() on s.MetricDefinitionId equals d.MetricDefinitionId
                where s.TenantId==tenant && (s.DimensionLabel==null || !s.DimensionLabel.StartsWith("LOCAL DEMO -")) && codes.Contains(d.Code) && s.PeriodStart>=p.Start && s.PeriodEnd<=p.End && s.PeriodStart.TimeOfDay == p.Start.TimeOfDay && (d.Description!="CURRENT_STATE_AT_CAPTURE" || s.CapturedAt<p.End)
                orderby d.Code,s.PeriodStart,s.DimensionId
                select new MetricRow(d.Code,d.Unit,d.Description!,s.DimensionType,s.DimensionId,s.DimensionLabel,s.NumericValue,s.PeriodStart,s.PeriodEnd,s.CapturedAt)).Take(5001).ToArrayAsync(ct);
            ReportingRules.Require(rows.Length<=5000,"REPORT_LIMIT_EXCEEDED",413);
            return rows.GroupBy(x=>new{x.Code,x.DimensionType,x.DimensionId}).Select(g=> {
                var latest=g.OrderByDescending(x=>x.CapturedAt).First();
                return latest.Semantics=="CURRENT_STATE_AT_CAPTURE"?latest:latest with{Value=g.Sum(x=>x.Value),Start=p.Start,End=p.End};
            }).OrderBy(x=>x.Code).ThenBy(x=>x.DimensionId).ToArray();
        }
        var current=await Read(period);var previous=await Read(new(period.Start-(period.End-period.Start),period.Start));
        return new(code,tenant,period,current,previous,current.Count==0?"NOT_AVAILABLE":"OBSERVED_DATA");
    }
    public async Task<EngagementDashboardPage> RisksAsync(Guid tenant,int page,int size,CancellationToken ct,IReadOnlyList<EngagementMember>? roster=null,EngagementQuery? query=null)
    {
        ReportingRules.Page(page,size);
        var now=Now;var financial=currentActor?.Permissions.Contains("INSIGHTS_FINANCIAL_READ")==true;
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
        var snapshots=await db.EngagementRisks.AsNoTracking().Where(x=>x.TenantId==tenant).ToDictionaryAsync(x=>x.CompanyId,ct);
        var people=roster is null?snapshots.Values.ToArray():roster.Select(m=>snapshots.TryGetValue(m.CompanyId,out var old)&&old.MembershipId==m.MembershipId?old:
            new EngagementRiskProjection{TenantId=tenant,CompanyId=m.CompanyId,MembershipId=m.MembershipId,SourceCalculatedAt=now}).ToArray();
        var scope=JsonSerializer.Serialize(new {version=MemberAssessmentContract.Version,facts=new {financialRead=financial}});
        var latest=await db.EngagementNarrativeJobs.AsNoTracking().Where(x=>x.TenantId==tenant && x.Status==EngagementJobStatus.SUCCEEDED && x.AssessmentJson!=null
                && x.RationaleSource==RationaleSource.AI && EF.Functions.JsonContains(x.AssessmentJson,scope))
            .GroupBy(x=>x.CompanyId).Select(g=>g.OrderByDescending(x=>x.CompletedAt).ThenByDescending(x=>x.JobId).First()).ToArrayAsync(ct);
        var jobs=latest.ToDictionary(x=>x.CompanyId);
        // Latest classification of each member (a member skipped in the last run keeps its previous flag).
        var flags=(await db.MemberEngagementFlags.AsNoTracking().Where(x=>x.TenantId==tenant).GroupBy(x=>x.CompanyId)
            .Select(g=>g.OrderByDescending(x=>x.PeriodDate).First()).ToArrayAsync(ct)).ToDictionary(x=>x.CompanyId);
        var evaluation=await db.EngagementEvaluations.AsNoTracking().Where(x=>x.TenantId==tenant).OrderByDescending(x=>x.PeriodDate).FirstOrDefaultAsync(ct);
        var monthEarlier=evaluation is null?null:await db.EngagementEvaluations.AsNoTracking()
            .Where(x=>x.TenantId==tenant&&x.PeriodDate<=evaluation.PeriodDate.AddDays(-28)).OrderByDescending(x=>x.PeriodDate).FirstOrDefaultAsync(ct);
        var rows=people.Select(member=>{jobs.TryGetValue(member.CompanyId,out var job);flags.TryGetValue(member.CompanyId,out var flag);
            var row=EngagementDashboard.Row(member,financial,MemberAssessmentContract.Read(job?.AssessmentJson),job);
            return row with {Flag=flag is not null&&flag.MembershipId==member.MembershipId?EngagementDashboard.Flag(flag):null};}).ToArray();
        var ordered=EngagementDashboard.Apply(rows,query).ToArray();
        await tx.CommitAsync(ct);
        return new(ordered.Skip((page-1)*size).Take(size).ToArray(),page,size,ordered.Length,now,
            EngagementDashboard.Summary(rows,evaluation,monthEarlier),EngagementFlagJson.Model(evaluation?.ModelJson));
    }

    public async Task PrivilegedAsync(Guid actor,Guid? tenant,string action,Guid? resource,Guid? correlation,CancellationToken ct)
    {db.AuditEvents.Add(new(){AuditEventId=Guid.NewGuid(),TenantId=tenant,Category=AuditCategory.PRIVILEGED_ACCESS,Action=action,ActorType=AuditActorType.ACCOUNT,ActorId=actor,ResourceType="Insights",ResourceId=resource,Result="SUCCESS",CorrelationId=correlation,OccurredAt=Now,IngestedAt=Now,IpAddress=OriginIp(actor)});await db.SaveChangesAsync(ct);}
    public async Task<ExportStatus> QueueAsync(Guid? tenant,Guid actor,ExportInput? report,AuditFilter? audit,CancellationToken ct,Guid? correlation=null)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync("export-request:"+actor,ct);
        var queued=await db.ReportExports.CountAsync(x=>x.RequestedByAccountId==actor && (x.Status==ExportJobStatus.QUEUED||x.Status==ExportJobStatus.PROCESSING),ct)+await db.AuditExports.CountAsync(x=>x.RequestedByAccountId==actor && (x.Status==ExportJobStatus.QUEUED||x.Status==ExportJobStatus.PROCESSING),ct);
        ReportingRules.Require(queued<ConfigInt("Exports:MaxOutstandingPerAccount",10,1,1000),"EXPORT_QUEUE_FULL",429);
        var id=Guid.NewGuid();
        ExportStatus result;
        if(report is not null){var job=new ReportExportJob{ReportExportJobId=id,TenantId=tenant??throw new InsightsFailure(400,"TENANT_SCOPE_REQUIRED"),RequestedByAccountId=actor,ReportCode=report.ReportCode,Format=report.Format,FilterJson=JsonSerializer.Serialize(report.Period,Json),Status=ExportJobStatus.QUEUED,RequestedAt=Now};db.ReportExports.Add(job);result=View(job);}
        else {var job=new AuditExportJob{AuditExportJobId=id,TenantId=tenant,RequestedByAccountId=actor,FilterJson=JsonSerializer.Serialize(audit,Json),Status=ExportJobStatus.QUEUED,RequestedAt=Now};db.AuditExports.Add(job);result=View(job);}
        db.AuditEvents.Add(new(){AuditEventId=ReportingRules.StableId("export-request:"+id),TenantId=tenant,Category=AuditCategory.PRIVILEGED_ACCESS,Action=audit is null?"REPORT_EXPORT_REQUEST":"AUDIT_EXPORT_REQUEST",ActorType=AuditActorType.ACCOUNT,ActorId=actor,ResourceType="ExportJob",ResourceId=id,Result="SUCCESS",CorrelationId=correlation,OccurredAt=Now,IngestedAt=Now,IpAddress=OriginIp(actor)});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;
    }
    public async Task<ExportStatus?> StatusAsync(Guid id,bool audit,Guid? tenant,Guid actor,CancellationToken ct)
    {
        if(audit){var job=await db.AuditExports.AsNoTracking().SingleOrDefaultAsync(x=>x.AuditExportJobId==id&&x.TenantId==tenant&&x.RequestedByAccountId==actor,ct);return job is null?null:View(job);}
        var report=await db.ReportExports.AsNoTracking().SingleOrDefaultAsync(x=>x.ReportExportJobId==id&&x.TenantId==tenant&&x.RequestedByAccountId==actor,ct);return report is null?null:View(report);
    }
    private ExportStatus View(ReportExportJob j)=>new(j.ReportExportJobId,j.ReportCode,j.Status==ExportJobStatus.READY&&j.ExpiresAt<=Now?ExportJobStatus.EXPIRED:j.Status,j.Format,j.RequestedAt,j.CompletedAt,j.ExpiresAt,j.ChecksumSha256);
    private ExportStatus View(AuditExportJob j)=>new(j.AuditExportJobId,"AUDIT",j.Status==ExportJobStatus.READY&&j.ExpiresAt<=Now?ExportJobStatus.EXPIRED:j.Status,"CSV",j.RequestedAt,j.CompletedAt,j.ExpiresAt,null);
    public async Task<ExportDownload> DownloadAsync(Guid id,bool audit,Guid? tenant,Guid actor,CancellationToken ct)
    {
        var status=await StatusAsync(id,audit,tenant,actor,ct)??throw new InsightsFailure(404,"EXPORT_NOT_FOUND");
        ReportingRules.Require(status.Status==ExportJobStatus.READY&&status.ExpiresAt>Now,"EXPORT_NOT_READY",409);
        var key=audit?await db.AuditExports.Where(x=>x.AuditExportJobId==id).Select(x=>x.ObjectKey).SingleAsync(ct):await db.ReportExports.Where(x=>x.ReportExportJobId==id).Select(x=>x.ObjectKey).SingleAsync(ct);
        var bytes=await files.ReadAsync(key!,ct);var checksum=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        ReportingRules.Require(status.Checksum is null || status.Checksum==checksum,"EXPORT_INTEGRITY_FAILED",503);
        return new(bytes,status.Format switch{"PDF"=>"application/pdf","XLSX"=>"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",_=>"text/csv; charset=utf-8"},key!,checksum);
    }
    public async Task<int> ProcessExportsAsync(CancellationToken ct)
    {
        // A session advisory lock survives transaction commit but is released on crash.
        // Other workers skip locked jobs; PROCESSING is recoverable, no lease columns needed.
        await db.Database.OpenConnectionAsync(ct);var done=0;
        try {
            var expiredReports=await db.ReportExports.Where(x=>x.Status==ExportJobStatus.READY&&x.ExpiresAt<=Now).OrderBy(x=>x.ExpiresAt).Take(20).ToArrayAsync(ct);
            var expiredAudits=await db.AuditExports.Where(x=>x.Status==ExportJobStatus.READY&&x.ExpiresAt<=Now).OrderBy(x=>x.ExpiresAt).Take(20).ToArrayAsync(ct);
            foreach(var j in expiredReports){files.Delete(j.ObjectKey!);j.Status=ExportJobStatus.EXPIRED;}
            foreach(var j in expiredAudits){files.Delete(j.ObjectKey!);j.Status=ExportJobStatus.EXPIRED;}
            await db.SaveChangesAsync(ct);
            var jobs=(await db.ReportExports.AsNoTracking().Where(x=>x.Status==ExportJobStatus.QUEUED||x.Status==ExportJobStatus.PROCESSING).OrderBy(x=>x.RequestedAt).Take(10).Select(x=>new{Id=x.ReportExportJobId,Audit=false}).ToArrayAsync(ct))
                .Concat(await db.AuditExports.AsNoTracking().Where(x=>x.Status==ExportJobStatus.QUEUED||x.Status==ExportJobStatus.PROCESSING).OrderBy(x=>x.RequestedAt).Take(10).Select(x=>new{Id=x.AuditExportJobId,Audit=true}).ToArrayAsync(ct));
            foreach(var item in jobs){var key=LockId("export-job:"+item.Id);
                var acquired=await db.Database.SqlQueryRaw<bool>("SELECT pg_try_advisory_lock({0}) AS \"Value\"",key).SingleAsync(ct);if(!acquired)continue;
                try {if(await ProcessAsync(item.Id,item.Audit,ct))done++;}
                finally{await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_unlock({0})",[key],CancellationToken.None);}
            }
            return done;
        }finally{await db.Database.CloseConnectionAsync();}
    }
    private async Task<bool> ProcessAsync(Guid id,bool audit,CancellationToken ct)
    {
        db.ChangeTracker.Clear();var aj=audit?await db.AuditExports.SingleAsync(x=>x.AuditExportJobId==id,ct):null;
        var rj=!audit?await db.ReportExports.SingleAsync(x=>x.ReportExportJobId==id,ct):null;
        if((aj?.Status??rj!.Status) is not(ExportJobStatus.QUEUED or ExportJobStatus.PROCESSING))return false;
        if(aj is not null)aj.Status=ExportJobStatus.PROCESSING;else rj!.Status=ExportJobStatus.PROCESSING;
        await db.SaveChangesAsync(ct);string? objectKey=null;
        try{
            IReadOnlyList<string[]> rows;
            if(aj is not null){var f=JsonSerializer.Deserialize<AuditFilter>(aj.FilterJson,Json)!;AuditRules.Validate(f);var events=await AuditQuery(aj.TenantId,f).Take(5001).ToArrayAsync(ct);ReportingRules.Require(events.Length<=5000,"EXPORT_LIMIT_EXCEEDED",413);
                rows=new[]{new[]{"OccurredAt (UTC+7)","Category","Action","ResourceType","ResourceId","Result","CorrelationId"}}.Concat(events.Select(x=>new[]{BizConnect.Time.VietnamTime.Local(x.OccurredAt).ToString("O"),x.Category.ToString(),x.Action,x.ResourceType,x.ResourceId?.ToString()??"",x.Result,x.CorrelationId?.ToString()??""})).ToArray();
            } else {var period=JsonSerializer.Deserialize<PeriodFilter>(rj!.FilterJson,Json)!;ReportingCatalog.Validate(rj.ReportCode,period);var result=await ReportAsync(rj.TenantId,rj.ReportCode,period,ct);
                ReportingRules.Require(result.Current.Count>0 && result.Availability=="OBSERVED_DATA","REPORT_DATA_UNAVAILABLE",409);
                rows=new[]{new[]{"Metric","Value","Unit","DimensionType","DimensionId","Dimension","Semantics","CapturedAt (UTC+7)"}}.Concat(result.Current.Select(x=>new[]{x.Code,x.Value.ToString(CultureInfo.InvariantCulture),x.Unit??"",x.DimensionType.ToString(),x.DimensionId?.ToString()??"",x.DimensionLabel??"",x.Semantics,BizConnect.Time.VietnamTime.Local(x.CapturedAt).ToString("O")})).ToArray();
            }
            var format=aj is not null?"CSV":rj!.Format;objectKey=id.ToString("N")+"."+format.ToLowerInvariant();
            var bytes=ExportRenderer.Render(format,rows,config["Exports:PdfFontFamily"]??"DejaVu Sans");
            await files.WriteAsync(objectKey,bytes,ct);var complete=Now;var expiry=complete.AddMinutes(ConfigInt("Exports:LifetimeMinutes",60,1,10080));
            ReportingRules.Require(expiry>complete,"EXPORT_LIFETIME_INVALID",503);
            if(aj is not null){aj.Status=ExportJobStatus.READY;aj.ObjectKey=objectKey;aj.CompletedAt=complete;aj.ExpiresAt=expiry;}
            else{rj!.Status=ExportJobStatus.READY;rj.ObjectKey=objectKey;rj.ChecksumSha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();rj.CompletedAt=complete;rj.ExpiresAt=expiry;}
            await db.SaveChangesAsync(ct);return true;
        }catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
        catch(Exception error){logger?.LogWarning("Insights export failed: {JobId}, {FailureCode}", id, error is InsightsFailure failure ? failure.Code : "EXPORT_PROCESSING_FAILED");if(objectKey is not null){try{files.Delete(objectKey);}catch{ /* Failed deletion never turns a failed job READY. */ }}if(aj is not null)aj.Status=ExportJobStatus.FAILED;else rj!.Status=ExportJobStatus.FAILED;await db.SaveChangesAsync(ct);return true;}
    }
}
