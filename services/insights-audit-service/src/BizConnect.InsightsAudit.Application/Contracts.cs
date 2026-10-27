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
public sealed record MetricRow(string Code, string Unit, string Semantics, MetricDimensionType DimensionType,
    Guid? DimensionId, string? DimensionLabel, decimal Value,
    DateTimeOffset Start, DateTimeOffset End, DateTimeOffset CapturedAt);
public sealed record ReportResult(string Code, Guid TenantId, PeriodFilter Period,
    IReadOnlyList<MetricRow> Current, IReadOnlyList<MetricRow> Previous, string Availability);
public sealed record ExportInput(string ReportCode, string Format, PeriodFilter Period);
public sealed record ExportStatus(Guid Id, string Kind, ExportJobStatus Status, string? Format,
    DateTimeOffset RequestedAt, DateTimeOffset? CompletedAt, DateTimeOffset? ExpiresAt, string? Checksum);
public sealed record ExportDownload(byte[] Bytes, string ContentType, string FileName, string Checksum);
// Authenticated owner adapters must construct this minimized envelope. Raw owner payloads
// are never accepted or persisted here. There is intentionally no public ingest endpoint.
public sealed record OwnerEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion,
    Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId,
    string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt, string? IpAddress = null);
public sealed record OwnerMetric(string Producer, string Code, Guid TenantId, string DimensionType,
    Guid? DimensionId, string? DimensionLabel, decimal Value,
    DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset CapturedAt);
public sealed record EngagementMemberContext(string? CompanyName,IReadOnlyList<string> Industries,int? ActiveSellPosts,
    int? OverdueInvoices,DateTimeOffset? OldestDueAt,DateTimeOffset CapturedAt);
public sealed record MembershipRenewalFact(string Status, DateTimeOffset? EndsAt, bool Renewed);
public interface IReportingStore
{
    Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant, AuditFilter filter, CancellationToken ct);
    Task<ReportResult> ReportAsync(Guid tenant, string code, PeriodFilter period, CancellationToken ct);
    Task<EngagementDashboardPage> RisksAsync(Guid tenant, int page, int size, CancellationToken ct, IReadOnlyList<EngagementMember>? roster = null);
    Task<ExportStatus> QueueAsync(Guid? tenant, Guid actor, ExportInput? report, AuditFilter? audit, CancellationToken ct, Guid? correlation = null);
    Task<ExportStatus?> StatusAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct);
    Task<ExportDownload> DownloadAsync(Guid id, bool audit, Guid? tenant, Guid actor, CancellationToken ct);
    Task PrivilegedAsync(Guid actor, Guid? tenant, string action, Guid? resource, Guid? correlation, CancellationToken ct);
    Task<bool> IngestAsync(OwnerEvidence evidence, CancellationToken ct);
    Task CaptureAsync(OwnerMetric metric, CancellationToken ct);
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
        new("INVOICE_PAID", "PAYMENT", "billing-payment-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("INVOICE_UNPAID", "PAYMENT", "billing-payment-service", "COUNT", "CURRENT_STATE_AT_CAPTURE"),
        new("PAYMENT_COLLECTED", "PAYMENT", "billing-payment-service", "AMOUNT", "SUCCEEDED_IN_PERIOD_GROSS_NOT_REVENUE")
    ];
    public static readonly string[] Families = ["MEMBERSHIP","EVENT_AND_COMMUNICATION","TRADE_PROMOTION","PAYMENT"];
    /// <summary>Owner services that publish daily metric snapshots, always per association.</summary>
    public static readonly string[] SnapshotProducers = Definitions.Select(x => x.Producer).Distinct().ToArray();
    public static Definition DefinitionFor(string code) => Definitions.SingleOrDefault(x => x.Code == code) ?? throw new InsightsFailure(400,"METRIC_NOT_SUPPORTED");
    public static void Validate(string code, PeriodFilter period)
    { ReportingRules.Require(Families.Contains(code),"REPORT_NOT_SUPPORTED"); ReportingRules.Period(period.Start,period.End); }
}
public sealed record SearchAudit(Guid? TenantId, AuditFilter Filter, Guid? Correlation) : IRequest<PageResult<AuditEvent>>;
public sealed record GetReport(Guid TenantId, string Code, PeriodFilter Period) : IRequest<ReportResult>;
public sealed record GetRisks(Guid TenantId, int Page, int Size) : IRequest<EngagementDashboardPage>;
public sealed record QueueExport(Guid? TenantId, ExportInput? Report, AuditFilter? Audit, Guid? Correlation) : IRequest<ExportStatus>;
public sealed record GetExport(Guid? TenantId, Guid Id, bool Audit) : IRequest<ExportStatus>;
public sealed record DownloadExport(Guid? TenantId, Guid Id, bool Audit) : IRequest<ExportDownload>;
