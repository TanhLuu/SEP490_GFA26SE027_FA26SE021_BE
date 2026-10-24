using MediatR;
namespace BizConnect.BillingPayment.Application.Insights;
public sealed record InsightMetric(string Producer,string Code,Guid? TenantId,string DimensionType,Guid? DimensionId,string? DimensionLabel,decimal Value,DateTimeOffset PeriodStart,DateTimeOffset PeriodEnd,DateTimeOffset CapturedAt);
public sealed record InsightEvidence(Guid EventId,string Producer,string EventType,int PayloadVersion,Guid? TenantId,string Category,string Action,string ResourceType,Guid? ResourceId,string Result,Guid? ActorId,Guid? CorrelationId,DateTimeOffset OccurredAt);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items,Guid? Next);
public sealed record EngagementPaymentFacts(Guid TenantId,Guid CompanyId,DateTimeOffset CapturedAt,int OverdueInvoices,DateTimeOffset? OldestDueAt);
public interface IEngagementPaymentReader { Task<EngagementPaymentFacts> ReadAsync(Guid tenant,Guid company,CancellationToken ct); }
public interface IInsightsReader {
 Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct);
 Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct);
}
public sealed record ReadInsightSnapshot(Guid? Tenant,DateTimeOffset Start,DateTimeOffset End):IRequest<IReadOnlyList<InsightMetric>>;
public sealed record ReadInsightEvidence(Guid? Tenant,string Channel,Guid? After,int Size):IRequest<InsightEvidencePage>;
public sealed class InsightsReadHandler(IInsightsReader reader):IRequestHandler<ReadInsightSnapshot,IReadOnlyList<InsightMetric>>,IRequestHandler<ReadInsightEvidence,InsightEvidencePage>{
 public Task<IReadOnlyList<InsightMetric>> Handle(ReadInsightSnapshot r,CancellationToken ct)=>reader.SnapshotAsync(r.Tenant,r.Start,r.End,ct);
 public Task<InsightEvidencePage> Handle(ReadInsightEvidence r,CancellationToken ct)=>reader.EvidenceAsync(r.Tenant,r.Channel,r.After,r.Size,ct);
}
