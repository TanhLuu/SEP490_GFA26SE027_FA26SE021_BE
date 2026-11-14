using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.Insights;
public sealed record InsightEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion, Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId, string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt, string? IpAddress = null);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items, Guid? Next);
public interface IInsightsStore
{
    Task<TenantStatusHistory[]> HistoryAsync(Guid? tenant, Guid? after, int size, CancellationToken ct);
    /// <summary>Administrative changes of this scope (platform settings when tenant is null).</summary>
    Task<AdminActivity[]> AdminActivityAsync(Guid? tenant, Guid? after, int size, CancellationToken ct) => Task.FromResult<AdminActivity[]>([]);
}
