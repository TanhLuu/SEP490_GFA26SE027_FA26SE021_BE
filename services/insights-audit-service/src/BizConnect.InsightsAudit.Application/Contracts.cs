using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using MediatR;
namespace BizConnect.InsightsAudit.Application;
public interface ICurrentActor
{
    Guid? AccountId { get; }
    string? IpAddress => null;
    Guid? TenantId { get; }
    string? Role { get; }
    IReadOnlySet<string> Permissions { get; }
}
public sealed record PeriodFilter(DateTimeOffset Start, DateTimeOffset End);
public sealed record AuditFilter(DateTimeOffset Start, DateTimeOffset End, string? Category = null,
    string? Action = null, string? ResourceType = null, Guid? ResourceId = null, Guid? ActorId = null,
    string? Result = null, Guid? CorrelationId = null, int Page = 1, int Size = 50, string? Search = null);
public sealed record AuditSynchronization(string Status, DateTimeOffset? LastSynchronizedAt);
public interface IAuditRefresh
{
    Task<AuditSynchronization> RefreshAsync(Guid? tenant, CancellationToken ct);
}
public sealed record PageResult<T>(IReadOnlyList<T> Items, int Page, int Size, int Total,
    AuditSynchronization? Synchronization = null);
public sealed record MetricRow(string Code, string Unit, string Semantics, string DimensionType,
    Guid? DimensionId, string? DimensionLabel, decimal Value,
    DateTimeOffset Start, DateTimeOffset End, DateTimeOffset CapturedAt);
public sealed record TenantReportBreakdown(Guid TenantId, IReadOnlyList<MetricRow> Metrics);
public sealed record MetricTrendPoint(string Code, string Semantics, DateTimeOffset Start,
    DateTimeOffset End, decimal Value, DateTimeOffset CapturedAt, int SourceTenantCount);
public sealed record ReportResult(string Code, Guid? TenantId, PeriodFilter Period,
    IReadOnlyList<MetricRow> Current, IReadOnlyList<MetricRow> Previous, string Availability,
    string? AggregationScope = null, int? SourceTenantCount = null,
    IReadOnlyList<TenantReportBreakdown>? TenantBreakdown = null,
    IReadOnlyList<MetricTrendPoint>? Trend = null);
public sealed record ExportInput(string ReportCode, string Format, PeriodFilter Period);
public sealed record ExportStatus(Guid Id, string Kind, string Status, string? Format,
    DateTimeOffset RequestedAt, DateTimeOffset? CompletedAt, DateTimeOffset? ExpiresAt, string? Checksum);
public sealed record ExportDownload(byte[] Bytes, string ContentType, string FileName, string Checksum);
// Authenticated owner adapters must construct this minimized envelope. Raw owner payloads
// are never accepted or persisted here. There is intentionally no public ingest endpoint.
public sealed record OwnerEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion,
    Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId,
    string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt, string? IpAddress = null);
public sealed record OwnerMetric(string Producer, string Code, Guid? TenantId, string DimensionType,
    Guid? DimensionId, string? DimensionLabel, decimal Value,
    DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset CapturedAt);
public sealed record AiRiskFact(Guid TenantId, Guid CompanyId, Guid? MembershipId, decimal? Score,
    string RiskLevel, string? ExplanationSummary, DateTimeOffset SourceCalculatedAt,
    RiskPolicyFact? Policy = null, MembershipRenewalFact? Renewal = null);
public sealed record MembershipRenewalFact(string Status, DateTimeOffset? EndsAt, bool Renewed);
/// <summary>Policy behind a policy-scored fact: its own thresholds replace the legacy fixed bands.</summary>
public sealed record RiskPolicyFact(string Version, int WindowDays, decimal LowThreshold, decimal MediumThreshold, string ContributionsJson, decimal AvailablePoints = 100);
/// <summary>NotifyHighRisk: the stored level is HIGH and no high-risk notice has been delivered for it yet.</summary>
public sealed record RiskWrite(string Status, bool NotifyHighRisk);
public interface IReportingStore
{
    Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant, AuditFilter filter, CancellationToken ct);
    Task<ReportResult> ReportAsync(Guid? tenant, string code, PeriodFilter period, CancellationToken ct);
    Task<PageResult<EngagementRiskProjection>> RisksAsync(Guid tenant, int page, int size, CancellationToken ct, string? riskLevel = null);
    Task<ExportStatus> QueueAsync(Guid? tenant, Guid actor, ExportInput? report, AuditFilter? audit, CancellationToken ct, Guid? correlation = null);
    Task<ExportStatus?> StatusAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct);
    Task<ExportDownload> DownloadAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct);
    Task PrivilegedAsync(Guid actor, Guid? tenant, string action, Guid? resource, Guid? correlation, CancellationToken ct);
    Task<bool> IngestAsync(OwnerEvidence evidence, CancellationToken ct);
    Task CaptureAsync(OwnerMetric metric, CancellationToken ct);
    Task<string> RiskAsync(AiRiskFact fact, CancellationToken ct);
    Task<RiskWrite> ApplyRiskAsync(AiRiskFact fact, CancellationToken ct);
    Task MarkHighRiskNotifiedAsync(Guid tenant, Guid company, DateTimeOffset sourceCalculatedAt, CancellationToken ct);
    /// <summary>Latest source calculation time per company of the tenant, for scheduling re-analysis.</summary>
    Task<IReadOnlyDictionary<Guid, DateTimeOffset>> LastAnalyzedAsync(Guid tenant, IReadOnlyCollection<Guid> companies, CancellationToken ct);
    Task<int> ProcessExportsAsync(CancellationToken ct);
}
public static class ReportingCatalog
{
    public sealed record Definition(string Code, string Family, string Producer, string Unit, string Semantics);
    public static readonly Definition[] Definitions = [
        new("MEMBERSHIP_ACTIVE", "MEMBERSHIP", "company-membership-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEMBERSHIP_SUSPENDED", "MEMBERSHIP", "company-membership-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEMBERSHIP_CREATED", "MEMBERSHIP", "company-membership-service", "COUNT", "CREATED_IN_PERIOD"),
        new("EVENT_TOTAL", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("EVENT_CREATED", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "CREATED_IN_PERIOD"),
        new("REGISTRATION_CONFIRMED", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("ATTENDANCE_RECORDED", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "RECORDED_IN_PERIOD"),
        new("CONTENT_PUBLISHED", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("SURVEY_RESPONSES", "EVENT_AND_COMMUNICATION", "community-event-service", "COUNT", "RECORDED_IN_PERIOD"),
        new("BUSINESS_NEEDS", "TRADE_PROMOTION", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("CONNECTIONS", "TRADE_PROMOTION", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("MEETINGS", "TRADE_PROMOTION", "b2b-networking-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("OUTCOMES", "TRADE_PROMOTION", "b2b-networking-service", "COUNT", "RECORDED_IN_PERIOD"),
        new("INVOICE_PAID", "PAYMENT", "billing-payment-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("INVOICE_UNPAID", "PAYMENT", "billing-payment-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("PAYMENT_COLLECTED", "PAYMENT", "billing-payment-service", "AMOUNT", "SUCCEEDED_IN_PERIOD_GROSS_NOT_REVENUE"),
        new("TENANTS_TOTAL", "PLATFORM", "platform-tenant-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("TENANTS_ACTIVE", "PLATFORM", "platform-tenant-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("SUBSCRIPTIONS_ACTIVE", "PLATFORM", "platform-tenant-service", "COUNT", "CURRENT_STATE_AT_CAPTURE")
    ];
    public static readonly string[] Families = ["MEMBERSHIP","EVENT_AND_COMMUNICATION","TRADE_PROMOTION","PAYMENT","ENGAGEMENT","PLATFORM"];
    public static Definition DefinitionFor(string code) => Definitions.SingleOrDefault(x => x.Code == code) ?? throw new InsightsFailure(400,"METRIC_NOT_SUPPORTED");
    public static void Validate(string code, PeriodFilter period)
    { ReportingRules.Require(Families.Contains(code),"REPORT_NOT_SUPPORTED"); ReportingRules.Period(period.Start,period.End); }
}
public sealed record SearchAudit(Guid? TenantId, AuditFilter Filter, Guid? Correlation) : IRequest<PageResult<AuditEvent>>;
public sealed record GetReport(Guid? TenantId, string Code, PeriodFilter Period) : IRequest<ReportResult>;
public sealed record GetRisks(Guid TenantId, int Page, int Size, string? RiskLevel = null) : IRequest<PageResult<EngagementRiskProjection>>;
public sealed record QueueExport(Guid? TenantId, ExportInput? Report, AuditFilter? Audit, Guid? Correlation) : IRequest<ExportStatus>;
public sealed record GetExport(Guid? TenantId, Guid Id, bool Audit) : IRequest<ExportStatus>;
public sealed record DownloadExport(Guid? TenantId, Guid Id, bool Audit) : IRequest<ExportDownload>;

public interface IEngagementAnalyzer { Task<AiRiskFact> AnalyzeAsync(Guid tenant,Guid company,Guid correlation,CancellationToken ct); }
public sealed record AnalyzeEngagement(Guid TenantId,Guid CompanyId,Guid Correlation):IRequest<string>;
public sealed class AnalyzeEngagementHandler(ICurrentActor actor,IReportingStore store,IEngagementAnalyzer analyzer,EngagementRiskRunner? runner=null):IRequestHandler<AnalyzeEngagement,string>
{
    public async Task<string> Handle(AnalyzeEngagement request,CancellationToken ct){
        new ReportingService(actor,store).Authorize(request.TenantId,"INSIGHTS_REPORT_READ");
        ReportingRules.Require(request.TenantId!=Guid.Empty&&request.CompanyId!=Guid.Empty,"INVALID_SUBJECT");
        // Same path as scheduled analysis, including the high-risk notice, when the policy runner is configured.
        if(runner is not null)return await runner.RunAsync(request.TenantId,request.CompanyId,request.Correlation,ct);
        var fact=await analyzer.AnalyzeAsync(request.TenantId,request.CompanyId,request.Correlation,ct);
        ReportingRules.Require(fact.TenantId==request.TenantId&&fact.CompanyId==request.CompanyId,"AI_SCOPE_MISMATCH",503);
        return await store.RiskAsync(fact,ct);
    }
}
