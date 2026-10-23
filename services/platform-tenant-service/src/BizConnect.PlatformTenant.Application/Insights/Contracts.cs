using MediatR;
namespace BizConnect.PlatformTenant.Application.Insights;
public sealed record InsightEvidence(Guid EventId,string Producer,string EventType,int PayloadVersion,Guid? TenantId,string Category,string Action,string ResourceType,Guid? ResourceId,string Result,Guid? ActorId,Guid? CorrelationId,DateTimeOffset OccurredAt,string? IpAddress = null);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items,Guid? Next);
public interface IInsightsReader {
 Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct);
}
public sealed record ReadInsightEvidence(Guid? Tenant,string Channel,Guid? After,int Size):IRequest<InsightEvidencePage>;
public sealed class InsightsReadHandler(IInsightsReader reader):IRequestHandler<ReadInsightEvidence,InsightEvidencePage>{
 public Task<InsightEvidencePage> Handle(ReadInsightEvidence r,CancellationToken ct)=>reader.EvidenceAsync(r.Tenant,r.Channel,r.After,r.Size,ct);
}
