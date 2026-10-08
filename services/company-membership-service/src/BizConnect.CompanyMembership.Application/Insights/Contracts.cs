using MediatR;
namespace BizConnect.CompanyMembership.Application.Insights;
public sealed record InsightMetric(string Producer,string Code,Guid? TenantId,string DimensionType,Guid? DimensionId,string? DimensionLabel,decimal Value,string? Currency,DateTimeOffset PeriodStart,DateTimeOffset PeriodEnd,DateTimeOffset CapturedAt);
public sealed record InsightEvidence(Guid EventId,string Producer,string EventType,int PayloadVersion,Guid? TenantId,string Category,string Action,string ResourceType,Guid? ResourceId,string Result,Guid? ActorId,Guid? CorrelationId,DateTimeOffset OccurredAt);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items,Guid? Next);
public sealed record MembershipActivity(Guid TenantId,Guid CompanyId,Guid MembershipId,bool MembershipActive,DateTimeOffset CapturedAt);
public interface IInsightsReader {
 Task<MembershipActivity?> EngagementAsync(Guid tenant,Guid company,CancellationToken ct);
 Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct);
 Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct);
}
public sealed record ReadInsightSnapshot(Guid? Tenant,DateTimeOffset Start,DateTimeOffset End):IRequest<IReadOnlyList<InsightMetric>>;
public sealed record ReadInsightEvidence(Guid? Tenant,string Channel,Guid? After,int Size):IRequest<InsightEvidencePage>;
public sealed class InsightsReadHandler(IInsightsReader reader):IRequestHandler<ReadInsightSnapshot,IReadOnlyList<InsightMetric>>,IRequestHandler<ReadInsightEvidence,InsightEvidencePage>{
 public Task<IReadOnlyList<InsightMetric>> Handle(ReadInsightSnapshot r,CancellationToken ct)=>reader.SnapshotAsync(r.Tenant,r.Start,r.End,ct);
 public Task<InsightEvidencePage> Handle(ReadInsightEvidence r,CancellationToken ct)=>reader.EvidenceAsync(r.Tenant,r.Channel,r.After,r.Size,ct);
}

public sealed record ReadEngagementActivity(Guid Tenant,Guid Company):IRequest<MembershipActivity?>;
public sealed class EngagementActivityHandler(IInsightsReader reader):IRequestHandler<ReadEngagementActivity,MembershipActivity?>{
 public Task<MembershipActivity?> Handle(ReadEngagementActivity r,CancellationToken ct)=>reader.EngagementAsync(r.Tenant,r.Company,ct);
}
