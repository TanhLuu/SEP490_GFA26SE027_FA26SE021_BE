using MediatR;
namespace BizConnect.CommunityEvent.Application.Insights;
public sealed record InsightMetric(string Producer,string Code,Guid? TenantId,string DimensionType,Guid? DimensionId,string? DimensionLabel,decimal Value,string? Currency,DateTimeOffset PeriodStart,DateTimeOffset PeriodEnd,DateTimeOffset CapturedAt);
public sealed record InsightEvidence(Guid EventId,string Producer,string EventType,int PayloadVersion,Guid? TenantId,string Category,string Action,string ResourceType,Guid? ResourceId,string Result,Guid? ActorId,Guid? CorrelationId,DateTimeOffset OccurredAt);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items,Guid? Next);
public sealed record CompanyActivity(Guid TenantId,Guid CompanyId,int AttendedEvents,int RespondedSurveys,DateTimeOffset WindowStart,DateTimeOffset WindowEnd,DateTimeOffset CapturedAt);
public interface IInsightsReader {
 Task<CompanyActivity> EngagementAsync(Guid tenant,Guid company,DateTimeOffset start,DateTimeOffset end,CancellationToken ct);
 Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct);
 Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct);
}
public sealed record ReadInsightSnapshot(Guid? Tenant,DateTimeOffset Start,DateTimeOffset End):IRequest<IReadOnlyList<InsightMetric>>;
public sealed record ReadInsightEvidence(Guid? Tenant,string Channel,Guid? After,int Size):IRequest<InsightEvidencePage>;
public sealed class InsightsReadHandler(IInsightsReader reader):IRequestHandler<ReadInsightSnapshot,IReadOnlyList<InsightMetric>>,IRequestHandler<ReadInsightEvidence,InsightEvidencePage>{
 public Task<IReadOnlyList<InsightMetric>> Handle(ReadInsightSnapshot r,CancellationToken ct)=>reader.SnapshotAsync(r.Tenant,r.Start,r.End,ct);
 public Task<InsightEvidencePage> Handle(ReadInsightEvidence r,CancellationToken ct)=>reader.EvidenceAsync(r.Tenant,r.Channel,r.After,r.Size,ct);
}

public sealed record ReadEngagementActivity(Guid Tenant,Guid Company,DateTimeOffset Start,DateTimeOffset End):IRequest<CompanyActivity>;
public sealed class EngagementActivityHandler(IInsightsReader reader):IRequestHandler<ReadEngagementActivity,CompanyActivity>{
 public Task<CompanyActivity> Handle(ReadEngagementActivity r,CancellationToken ct)=>reader.EngagementAsync(r.Tenant,r.Company,r.Start,r.End,ct);
}
