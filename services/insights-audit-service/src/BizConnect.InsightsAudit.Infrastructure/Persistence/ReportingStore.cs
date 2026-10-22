using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Infrastructure.Exports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
namespace BizConnect.InsightsAudit.Infrastructure.Persistence;
public sealed class ReportingStore(InsightsAuditDbContext db,IExportFiles files,TimeProvider clock,IConfiguration config,ILogger<ReportingStore>? logger = null, ICurrentActor? currentActor = null) : IReportingStore
{
    private string? OriginIp(Guid actor) => currentActor?.AccountId == actor
        ? ReportingRules.NormalizeIpAddress(currentActor.IpAddress) : null;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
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
                db.MetricDefinitions.Add(new(){MetricDefinitionId=id,Code=definition.Code,Name=definition.Code,
                    Domain=definition.Family switch{"EVENT_AND_COMMUNICATION"=>"EVENT","TRADE_PROMOTION"=>"NETWORKING",_=>definition.Family},
                    Unit=definition.Unit,Description=definition.Semantics,Status="ACTIVE"});
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<bool> IngestAsync(OwnerEvidence e,CancellationToken ct)
    {
        ReportingRules.Require(e.EventId!=Guid.Empty && e.PayloadVersion==1 && e.OccurredAt.Offset==TimeSpan.Zero && e.OccurredAt<=Now.AddSeconds(30),"INVALID_EVIDENCE");
        ReportingRules.Require(new[]{"iam-service","platform-tenant-service","company-membership-service","community-event-service","b2b-networking-service","billing-payment-service","notification-service"}.Contains(e.Producer),"INVALID_PRODUCER");
        ReportingRules.Require(e.Category is "SECURITY" or "BUSINESS" or "ADMIN" or "PAYMENT" or "PRIVILEGED_ACCESS");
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
            ReportingRules.Require(old.Status=="PROCESSED","EVENT_NOT_PROCESSED",409);await tx.CommitAsync(ct);return false;
        }
        db.Inbox.Add(new(){EventId=e.EventId,EventType=e.EventType,ProducerService=e.Producer,AggregateType=e.ResourceType,AggregateId=e.ResourceId,PayloadVersion=e.PayloadVersion,Payload=payload,OccurredAt=e.OccurredAt,ReceivedAt=Now,ProcessedAt=Now,Status="PROCESSED"});
        db.AuditEvents.Add(new(){AuditEventId=e.EventId,TenantId=e.TenantId,Category=e.Category,Action=e.Action,ActorType=e.ActorId is null?"SYSTEM":"ACCOUNT",ActorId=e.ActorId,ResourceType=e.ResourceType,ResourceId=e.ResourceId,Result=e.Result,CorrelationId=e.CorrelationId,OccurredAt=e.OccurredAt,IngestedAt=Now,IpAddress=e.IpAddress});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return true;
    }
    public async Task CaptureAsync(OwnerMetric value,CancellationToken ct)
    {
        var definition=ReportingCatalog.DefinitionFor(value.Code);
        ReportingRules.Require(value.Producer==definition.Producer,"METRIC_OWNER_MISMATCH",403);
        ReportingRules.Period(value.PeriodStart,value.PeriodEnd);
        ReportingRules.Require(value.CapturedAt.Offset==TimeSpan.Zero && value.CapturedAt<=Now.AddSeconds(30) && value.Value>=0);
        ReportingRules.Require(value.TenantId!=Guid.Empty && value.DimensionId!=Guid.Empty);
        ReportingRules.Require(value.DimensionType is "NONE" or "PACKAGE" or "INDUSTRY" or "EVENT_TYPE" or "OTHER");
        ReportingRules.Require((value.DimensionType=="NONE")== (value.DimensionId is null));
        ReportingRules.Require(value.DimensionLabel is null || value.DimensionLabel.Length<=200);
        value=value with{CapturedAt=Micro(value.CapturedAt)};
        var metricId=ReportingRules.StableId("metric:"+value.Code);
        var snapshotId=ReportingRules.StableId(JsonSerializer.Serialize(new {metricId,value.TenantId,value.DimensionType,value.DimensionId,value.PeriodStart,value.PeriodEnd},Json));
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync("snapshot:"+snapshotId,ct);
        var row=await db.MetricSnapshots.SingleOrDefaultAsync(x=>x.MetricDefinitionId==metricId && x.TenantId==value.TenantId && x.DimensionType==value.DimensionType && x.DimensionId==value.DimensionId && x.PeriodStart==value.PeriodStart && x.PeriodEnd==value.PeriodEnd,ct);
        if(row is not null && row.CapturedAt>value.CapturedAt){await tx.CommitAsync(ct);return;}
        if(row is not null && row.CapturedAt==value.CapturedAt) {
            ReportingRules.Require(row.NumericValue==value.Value && row.DimensionLabel==value.DimensionLabel,"SNAPSHOT_REPLAY_CONFLICT",409);await tx.CommitAsync(ct);return;
        }
        if(!await db.MetricDefinitions.AnyAsync(x=>x.MetricDefinitionId==metricId,ct)){
            // Different dimensions can race while registering the shared definition.
            await LockAsync("definition:"+metricId,ct);
            if(!await db.MetricDefinitions.AnyAsync(x=>x.MetricDefinitionId==metricId,ct))db.MetricDefinitions.Add(new(){MetricDefinitionId=metricId,Code=value.Code,Name=value.Code,Domain=definition.Family switch{"EVENT_AND_COMMUNICATION"=>"EVENT","TRADE_PROMOTION"=>"NETWORKING",_=>definition.Family},Unit=definition.Unit,Description=definition.Semantics,Status="ACTIVE"});
        }
        if(row is null){row=new(){MetricSnapshotId=snapshotId,MetricDefinitionId=metricId,TenantId=value.TenantId,DimensionType=value.DimensionType,DimensionId=value.DimensionId,PeriodStart=value.PeriodStart,PeriodEnd=value.PeriodEnd};db.MetricSnapshots.Add(row);}
        row.NumericValue=value.Value;row.DimensionLabel=value.DimensionLabel;row.CapturedAt=value.CapturedAt;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<string> RiskAsync(AiRiskFact f,CancellationToken ct)=>(await ApplyRiskAsync(f,ct)).Status;
    public async Task<RiskWrite> ApplyRiskAsync(AiRiskFact f,CancellationToken ct)
    {
        // Only the authorized private AI adapter supplies these derived facts.
        ReportingRules.Require(f.TenantId!=Guid.Empty && f.CompanyId!=Guid.Empty && f.MembershipId!=Guid.Empty);
        ReportingRules.Require(f.Score is >=0 and <=100 || f.Score is null && f.RiskLevel == "UNKNOWN", "AI_SCORE_OUT_OF_RANGE");
        // Policy-scored facts are checked against their own thresholds; legacy facts keep the fixed v1 bands.
        var (low,medium)=f.Policy is { } p?(p.LowThreshold,p.MediumThreshold):(70m,40m);
        ReportingRules.Require(f.Policy is null || f.Policy.Version.Length is >0 and <=64 && f.Policy.WindowDays is >=1 and <=366 && medium<=low && f.Policy.ContributionsJson.Length<=16384,"AI_RISK_CONTRACT_INVALID");
        ReportingRules.Require(f.Score is null ? f.RiskLevel == "UNKNOWN" : f.Score>=low?f.RiskLevel=="LOW":f.Score>=medium?f.RiskLevel=="MEDIUM":f.RiskLevel=="HIGH","AI_RISK_CONTRACT_INVALID");
        ReportingRules.Require(f.RiskLevel is "LOW" or "MEDIUM" or "HIGH" or "UNKNOWN");
        ReportingRules.Require(EngagementMlRules.Valid(f.RiskProbability, f.MlModelVersion, f.MlStatus), "AI_ML_CONTRACT_INVALID");
        ReportingRules.Require(f.ExplanationSummary is null || f.ExplanationSummary.Length<=3000);
        ReportingRules.Require(f.SourceCalculatedAt.Offset==TimeSpan.Zero && f.SourceCalculatedAt<=Now.AddSeconds(30));
        ReportingRules.Require(f.Renewal is null || f.Renewal.Status is "ACTIVE" or "EXPIRING" or "EXPIRED" or "NONE", "SOURCE_CONTRACT_INVALID", 503);
        f=f with{SourceCalculatedAt=Micro(f.SourceCalculatedAt)};
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync($"risk:{f.TenantId}:{f.CompanyId}",ct);
        var row=await db.EngagementRisks.SingleOrDefaultAsync(x=>x.TenantId==f.TenantId && x.CompanyId==f.CompanyId,ct);
        bool Pending(EngagementRiskProjection r)=>r.RiskLevel=="HIGH" && r.HighRiskNotifiedAt is null;
        if(row is not null && row.SourceCalculatedAt>f.SourceCalculatedAt){await tx.CommitAsync(ct);return new("STALE",Pending(row));}
        if(row is not null && row.SourceCalculatedAt==f.SourceCalculatedAt){ReportingRules.Require(row.Score==f.Score && row.RiskLevel==f.RiskLevel && row.MembershipId==f.MembershipId && row.ExplanationSummary==f.ExplanationSummary && row.RiskProbability==f.RiskProbability && row.MlModelVersion==f.MlModelVersion && row.MlStatus==f.MlStatus,"RISK_REPLAY_CONFLICT",409);await tx.CommitAsync(ct);return new("REPLAY",Pending(row));}
        if(row is null){row=new(){EngagementRiskProjectionId=ReportingRules.StableId($"risk:{f.TenantId}:{f.CompanyId}"),TenantId=f.TenantId,CompanyId=f.CompanyId};db.EngagementRisks.Add(row);}
        // Staying HIGH keeps the earlier notice; leaving HIGH re-arms it for the next time the member becomes HIGH.
        if(f.RiskLevel!="HIGH")row.HighRiskNotifiedAt=null;
        row.MembershipId=f.MembershipId;row.Score=f.Score;row.RiskLevel=f.RiskLevel;row.ExplanationSummary=f.ExplanationSummary;row.SourceCalculatedAt=f.SourceCalculatedAt;row.UpdatedAt=Now;
        row.AvailablePoints=f.Policy?.AvailablePoints??100;row.RenewalStatus=f.Renewal?.Status??"NONE";row.MembershipEndsAt=f.Renewal?.EndsAt;row.Renewed=f.Renewal?.Renewed??false;
        row.PolicyVersion=f.Policy?.Version;row.WindowDays=f.Policy?.WindowDays;row.ContributionsJson=f.Policy?.ContributionsJson;
        row.RiskProbability=f.RiskProbability;row.MlModelVersion=f.MlModelVersion;row.MlStatus=f.MlStatus;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new("APPLIED",Pending(row));
    }
    public async Task MarkHighRiskNotifiedAsync(Guid tenant,Guid company,DateTimeOffset sourceCalculatedAt,CancellationToken ct)
    {
        // Only the analysis that was notified is marked; a newer one in the meantime decides for itself.
        var calculated=Micro(sourceCalculatedAt);var now=Now;
        await db.EngagementRisks.Where(x=>x.TenantId==tenant && x.CompanyId==company && x.RiskLevel=="HIGH" && x.HighRiskNotifiedAt==null && x.SourceCalculatedAt==calculated)
            .ExecuteUpdateAsync(s=>s.SetProperty(x=>x.HighRiskNotifiedAt,now),ct);
    }
    public async Task<IReadOnlyDictionary<Guid,DateTimeOffset>> LastAnalyzedAsync(Guid tenant,IReadOnlyCollection<Guid> companies,CancellationToken ct)=>
        await db.EngagementRisks.AsNoTracking().Where(x=>x.TenantId==tenant && companies.Contains(x.CompanyId) && x.PolicyVersion != null && x.PolicyVersion.StartsWith("activity-v3:")).ToDictionaryAsync(x=>x.CompanyId,x=>x.SourceCalculatedAt,ct);
    private IQueryable<AuditEvent> AuditQuery(Guid? tenant,AuditFilter f)
    {
        // A null scope is authorized platform oversight, including tenant-owned evidence.
        // Tenant callers always pass their explicit tenant after ReportingService authorization.
        var query=db.AuditEvents.AsNoTracking().Where(x=>(tenant==null || x.TenantId==tenant) && x.OccurredAt>=f.Start && x.OccurredAt<f.End);
        // Older collector runs may have copied private B2B blocks. Keep the immutable
        // evidence internally, but exclude it from both audit pages and CSV exports.
        query=query.Where(x=>!(x.ResourceType=="Connection" && x.Action=="Connection_BLOCKED" &&
            db.Inbox.Any(i=>i.EventId==x.AuditEventId && i.ProducerService=="b2b-networking-service")));
        if(f.Category is not null)query=query.Where(x=>x.Category==f.Category);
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
            // Shared by paged reads and CSV jobs; apply before pagination and counting.
            query = query.Where(x => x.Action.ToLower().Contains(text) || x.ResourceType.ToLower().Contains(text) ||
                x.Category.ToLower().Contains(text) || x.Result.ToLower().Contains(text) ||
                (x.IpAddress != null && x.IpAddress.ToLower().Contains(text)) ||
                (identity != null && (x.AuditEventId == identity || x.ActorId == identity ||
                    x.ResourceId == identity || x.CorrelationId == identity)));
        }
        return query.OrderByDescending(x=>x.OccurredAt).ThenByDescending(x=>x.AuditEventId);
    }
    public async Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant,AuditFilter f,CancellationToken ct)
    {var query=AuditQuery(tenant,f);return new(await query.Skip((f.Page-1)*f.Size).Take(f.Size).ToArrayAsync(ct),f.Page,f.Size,await query.CountAsync(ct));}
    public async Task<ReportResult> ReportAsync(Guid? tenant,string code,PeriodFilter period,CancellationToken ct)
    {
        if(code=="ENGAGEMENT"){
            ReportingRules.Require(tenant is not null,"TENANT_SCOPE_REQUIRED");
            var risks=await db.EngagementRisks.AsNoTracking().Where(x=>x.TenantId==tenant).OrderBy(x=>x.CompanyId).Take(5001).ToArrayAsync(ct);
            ReportingRules.Require(risks.Length<=5000,"REPORT_LIMIT_EXCEEDED",413);
            var rows=risks.Where(x=>x.Score!=null && x.SourceCalculatedAt>=period.Start&&x.SourceCalculatedAt<period.End).Select(x=>new MetricRow("ENGAGEMENT_SCORE","SCORE_0_100","LATEST_AI_CALCULATION_NOT_PERIOD_SUM","COMPANY",x.CompanyId,x.RiskLevel,x.Score!.Value,period.Start,period.End,x.SourceCalculatedAt)).ToArray();
            // Latest-only projection cannot reconstruct overwritten historical comparisons.
            return new(code,tenant,period,rows,[],rows.Length==0?"NOT_AVAILABLE":"LATEST_AI_PROJECTION");
        }
        var codes=ReportingCatalog.Definitions.Where(x=>x.Family==code).Select(x=>x.Code).ToArray();
        if (tenant is null && code is "MEMBERSHIP" or "EVENT_AND_COMMUNICATION" or "TRADE_PROMOTION") {
            var raw = await (from snapshot in db.MetricSnapshots.AsNoTracking()
                join definition in db.MetricDefinitions.AsNoTracking() on snapshot.MetricDefinitionId equals definition.MetricDefinitionId
                where snapshot.TenantId != null && snapshot.DimensionType == "NONE" && codes.Contains(definition.Code)
                    && snapshot.PeriodStart >= period.Start && snapshot.PeriodEnd <= period.End
                    && (definition.Description != "CURRENT_STATE_AT_CAPTURE" || snapshot.CapturedAt < period.End)
                    && (snapshot.DimensionLabel == null || !snapshot.DimensionLabel.StartsWith("LOCAL DEMO -"))
                select new TenantMetric(snapshot.TenantId.GetValueOrDefault(), new MetricRow(definition.Code, definition.Unit,
                    definition.Description!, snapshot.DimensionType, snapshot.DimensionId, snapshot.DimensionLabel,
                    snapshot.NumericValue, snapshot.PeriodStart, snapshot.PeriodEnd, snapshot.CapturedAt)))
                .Take(5001).ToArrayAsync(ct);
            ReportingRules.Require(raw.Length <= 5000, "REPORT_LIMIT_EXCEEDED", 413);
            var aggregate = PlatformAggregation.Sum(raw, period);
            // Do not compare different tenant cohorts as if coverage were identical.
            return new(code, null, period, aggregate, [], aggregate.Count == 0 ? "NOT_AVAILABLE" : "OBSERVED_DATA",
                "SYNCED_TENANTS", raw.Select(x => x.TenantId).Distinct().Count(),
                PlatformAggregation.Breakdown(raw), PlatformAggregation.Trend(raw));
        }

        IReadOnlyList<MetricRow> currentSnapshots = [];
        async Task<IReadOnlyList<MetricRow>> Read(PeriodFilter p) {
            var rows=await (from s in db.MetricSnapshots.AsNoTracking() join d in db.MetricDefinitions.AsNoTracking() on s.MetricDefinitionId equals d.MetricDefinitionId
                where s.TenantId==tenant && (s.DimensionLabel==null || !s.DimensionLabel.StartsWith("LOCAL DEMO -")) && codes.Contains(d.Code) && s.PeriodStart>=p.Start && s.PeriodEnd<=p.End && (d.Description!="CURRENT_STATE_AT_CAPTURE" || s.CapturedAt<p.End)
                orderby d.Code,s.PeriodStart,s.DimensionId
                select new MetricRow(d.Code,d.Unit,d.Description!,s.DimensionType,s.DimensionId,s.DimensionLabel,s.NumericValue,s.PeriodStart,s.PeriodEnd,s.CapturedAt)).Take(5001).ToArrayAsync(ct);
            ReportingRules.Require(rows.Length<=5000,"REPORT_LIMIT_EXCEEDED",413);
            if (tenant is null && p == period) currentSnapshots = rows;
            return rows.GroupBy(x=>new{x.Code,x.DimensionType,x.DimensionId}).Select(g=> {
                var latest=g.OrderByDescending(x=>x.CapturedAt).First();
                return latest.Semantics=="CURRENT_STATE_AT_CAPTURE"?latest:latest with{Value=g.Sum(x=>x.Value),Start=p.Start,End=p.End};
            }).OrderBy(x=>x.Code).ThenBy(x=>x.DimensionId).ToArray();
        }
        var current=await Read(period);var previous=await Read(new(period.Start-(period.End-period.Start),period.Start));
        return new(code,tenant,period,current,previous,current.Count==0?"NOT_AVAILABLE":"OBSERVED_DATA",
            Trend: tenant is null ? PlatformAggregation.Trend(currentSnapshots.Select(x => new TenantMetric(Guid.Empty, x)).ToArray(), global: true) : null);
    }
    public async Task<PageResult<EngagementRiskProjection>> RisksAsync(Guid tenant,int page,int size,CancellationToken ct,string? riskLevel=null)
    {ReportingRules.Require(riskLevel is null or "LOW" or "MEDIUM" or "HIGH" or "UNKNOWN","INVALID_RISK_LEVEL"); var q=db.EngagementRisks.AsNoTracking().Where(x=>x.TenantId==tenant && (riskLevel==null || x.RiskLevel==riskLevel)).OrderByDescending(x=>x.SourceCalculatedAt).ThenBy(x=>x.CompanyId);return new(await q.Skip((page-1)*size).Take(size).ToArrayAsync(ct),page,size,await q.CountAsync(ct));}
    public async Task PrivilegedAsync(Guid actor,Guid? tenant,string action,Guid? resource,Guid? correlation,CancellationToken ct)
    {db.AuditEvents.Add(new(){AuditEventId=Guid.NewGuid(),TenantId=tenant,Category="PRIVILEGED_ACCESS",Action=action,ActorType="ACCOUNT",ActorId=actor,ResourceType="Insights",ResourceId=resource,Result="SUCCESS",CorrelationId=correlation,OccurredAt=Now,IngestedAt=Now,IpAddress=OriginIp(actor)});await db.SaveChangesAsync(ct);}
    public async Task<ExportStatus> QueueAsync(Guid? tenant,Guid actor,ExportInput? report,AuditFilter? audit,CancellationToken ct,Guid? correlation=null)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);await LockAsync("export-request:"+actor,ct);
        var queued=await db.ReportExports.CountAsync(x=>x.RequestedByAccountId==actor && (x.Status=="QUEUED"||x.Status=="PROCESSING"),ct)+await db.AuditExports.CountAsync(x=>x.RequestedByAccountId==actor && (x.Status=="QUEUED"||x.Status=="PROCESSING"),ct);
        ReportingRules.Require(queued<ConfigInt("Exports:MaxOutstandingPerAccount",10,1,1000),"EXPORT_QUEUE_FULL",429);
        var id=Guid.NewGuid();
        ExportStatus result;
        if(report is not null){var job=new ReportExportJob{ReportExportJobId=id,TenantId=tenant,RequestedByAccountId=actor,ReportCode=report.ReportCode,Format=report.Format,FilterJson=JsonSerializer.Serialize(report.Period,Json),Status="QUEUED",RequestedAt=Now};db.ReportExports.Add(job);result=View(job);}
        else {var job=new AuditExportJob{AuditExportJobId=id,TenantId=tenant,RequestedByAccountId=actor,FilterJson=JsonSerializer.Serialize(audit,Json),Status="QUEUED",RequestedAt=Now};db.AuditExports.Add(job);result=View(job);}
        db.AuditEvents.Add(new(){AuditEventId=ReportingRules.StableId("export-request:"+id),TenantId=tenant,Category="PRIVILEGED_ACCESS",Action=audit is null?"REPORT_EXPORT_REQUEST":"AUDIT_EXPORT_REQUEST",ActorType="ACCOUNT",ActorId=actor,ResourceType="ExportJob",ResourceId=id,Result="SUCCESS",CorrelationId=correlation,OccurredAt=Now,IngestedAt=Now,IpAddress=OriginIp(actor)});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return result;
    }
    public async Task<ExportStatus?> StatusAsync(Guid id,bool audit,Guid? tenant,Guid actor,CancellationToken ct)
    {
        if(audit){var job=await db.AuditExports.AsNoTracking().SingleOrDefaultAsync(x=>x.AuditExportJobId==id&&x.TenantId==tenant&&x.RequestedByAccountId==actor,ct);return job is null?null:View(job);}
        var report=await db.ReportExports.AsNoTracking().SingleOrDefaultAsync(x=>x.ReportExportJobId==id&&x.TenantId==tenant&&x.RequestedByAccountId==actor,ct);return report is null?null:View(report);
    }
    private ExportStatus View(ReportExportJob j)=>new(j.ReportExportJobId,j.ReportCode,j.Status=="READY"&&j.ExpiresAt<=Now?"EXPIRED":j.Status,j.Format,j.RequestedAt,j.CompletedAt,j.ExpiresAt,j.ChecksumSha256);
    private ExportStatus View(AuditExportJob j)=>new(j.AuditExportJobId,"AUDIT",j.Status=="READY"&&j.ExpiresAt<=Now?"EXPIRED":j.Status,"CSV",j.RequestedAt,j.CompletedAt,j.ExpiresAt,null);
    public async Task<ExportDownload> DownloadAsync(Guid id,bool audit,Guid? tenant,Guid actor,CancellationToken ct)
    {
        var status=await StatusAsync(id,audit,tenant,actor,ct)??throw new InsightsFailure(404,"EXPORT_NOT_FOUND");
        ReportingRules.Require(status.Status=="READY"&&status.ExpiresAt>Now,"EXPORT_NOT_READY",409);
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
            var expiredReports=await db.ReportExports.Where(x=>x.Status=="READY"&&x.ExpiresAt<=Now).OrderBy(x=>x.ExpiresAt).Take(20).ToArrayAsync(ct);
            var expiredAudits=await db.AuditExports.Where(x=>x.Status=="READY"&&x.ExpiresAt<=Now).OrderBy(x=>x.ExpiresAt).Take(20).ToArrayAsync(ct);
            foreach(var j in expiredReports){files.Delete(j.ObjectKey!);j.Status="EXPIRED";}
            foreach(var j in expiredAudits){files.Delete(j.ObjectKey!);j.Status="EXPIRED";}
            await db.SaveChangesAsync(ct);
            var jobs=(await db.ReportExports.AsNoTracking().Where(x=>x.Status=="QUEUED"||x.Status=="PROCESSING").OrderBy(x=>x.RequestedAt).Take(10).Select(x=>new{Id=x.ReportExportJobId,Audit=false}).ToArrayAsync(ct))
                .Concat(await db.AuditExports.AsNoTracking().Where(x=>x.Status=="QUEUED"||x.Status=="PROCESSING").OrderBy(x=>x.RequestedAt).Take(10).Select(x=>new{Id=x.AuditExportJobId,Audit=true}).ToArrayAsync(ct));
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
        if((aj?.Status??rj!.Status) is not("QUEUED" or "PROCESSING"))return false;
        if(aj is not null)aj.Status="PROCESSING";else rj!.Status="PROCESSING";
        await db.SaveChangesAsync(ct);string? objectKey=null;
        try{
            IReadOnlyList<string[]> rows;
            if(aj is not null){var f=JsonSerializer.Deserialize<AuditFilter>(aj.FilterJson,Json)!;ReportingService.Validate(f);var events=await AuditQuery(aj.TenantId,f).Take(5001).ToArrayAsync(ct);ReportingRules.Require(events.Length<=5000,"EXPORT_LIMIT_EXCEEDED",413);
                rows=new[]{new[]{"OccurredAt","Category","Action","ResourceType","ResourceId","Result","CorrelationId"}}.Concat(events.Select(x=>new[]{x.OccurredAt.ToString("O"),x.Category,x.Action,x.ResourceType,x.ResourceId?.ToString()??"",x.Result,x.CorrelationId?.ToString()??""})).ToArray();
            } else {var period=JsonSerializer.Deserialize<PeriodFilter>(rj!.FilterJson,Json)!;ReportingCatalog.Validate(rj.ReportCode,period);var result=await ReportAsync(rj.TenantId,rj.ReportCode,period,ct);
                // ENGAGEMENT is a latest-only authoritative projection, not a period metric snapshot.
                ReportingRules.Require(result.Current.Count>0 && (result.Availability=="OBSERVED_DATA" ||
                    rj.ReportCode=="ENGAGEMENT" && result.Availability=="LATEST_AI_PROJECTION"),"REPORT_DATA_UNAVAILABLE",409);
                rows=new[]{new[]{"Metric","Value","Unit","DimensionType","DimensionId","Dimension","Semantics","CapturedAt"}}.Concat(result.Current.Select(x=>new[]{x.Code,x.Value.ToString(CultureInfo.InvariantCulture),x.Unit??"",x.DimensionType,x.DimensionId?.ToString()??"",x.DimensionLabel??"",x.Semantics,x.CapturedAt.ToString("O")})).ToArray();
            }
            var format=aj is not null?"CSV":rj!.Format;objectKey=id.ToString("N")+"."+format.ToLowerInvariant();
            var bytes=ExportRenderer.Render(format,rows,config["Exports:PdfFontFamily"]??"DejaVu Sans");
            await files.WriteAsync(objectKey,bytes,ct);var complete=Now;var expiry=complete.AddMinutes(ConfigInt("Exports:LifetimeMinutes",60,1,10080));
            ReportingRules.Require(expiry>complete,"EXPORT_LIFETIME_INVALID",503);
            if(aj is not null){aj.Status="READY";aj.ObjectKey=objectKey;aj.CompletedAt=complete;aj.ExpiresAt=expiry;}
            else{rj!.Status="READY";rj.ObjectKey=objectKey;rj.ChecksumSha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();rj.CompletedAt=complete;rj.ExpiresAt=expiry;}
            await db.SaveChangesAsync(ct);return true;
        }catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
        catch(Exception error){logger?.LogWarning("Insights export failed: {JobId}, {FailureCode}", id, error is InsightsFailure failure ? failure.Code : "EXPORT_PROCESSING_FAILED");if(objectKey is not null){try{files.Delete(objectKey);}catch{ /* Failed deletion never turns a failed job READY. */ }}if(aj is not null)aj.Status="FAILED";else rj!.Status="FAILED";await db.SaveChangesAsync(ct);return true;}
    }
}
