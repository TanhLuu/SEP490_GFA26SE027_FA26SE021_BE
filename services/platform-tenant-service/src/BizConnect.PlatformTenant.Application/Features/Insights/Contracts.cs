using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.Insights;
public sealed record InsightEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion, Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId, string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt, string? IpAddress = null);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items, Guid? Next);
public interface IInsightsStore
{
    Task<BizConnect.PlatformTenant.Domain.Entities.TenantStatusHistory[]> HistoryAsync(Guid? tenant, Guid? after, int size, CancellationToken ct);
}
