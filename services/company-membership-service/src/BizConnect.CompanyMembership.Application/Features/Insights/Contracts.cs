using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Insights;
public sealed record InsightMetric(string Producer, string Code, Guid? TenantId, string DimensionType, Guid? DimensionId, string? DimensionLabel, decimal Value, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset CapturedAt);
public sealed record InsightEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion, Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId, string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items, Guid? Next);
public interface IInsightsStore
{
    Task<T> InSnapshotAsync<T>(Func<DateTimeOffset, CancellationToken, Task<T>> work, CancellationToken ct);
    Task<int> CreatedCountAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
    Task<int> StatusCountAsync(Guid tenant, MembershipStatus status, CancellationToken ct);
    Task<MembershipPackageCount[]> PackageCountsAsync(Guid tenant, CancellationToken ct);
    Task<MembershipHistory[]> HistoryAsync(Guid tenant, Guid? after, int size, CancellationToken ct);
    /// <summary>Administrative changes of this scope (platform-wide records when tenant is null).</summary>
    Task<AdminActivity[]> AdminActivityAsync(Guid? tenant, Guid? after, int size, CancellationToken ct) => Task.FromResult<AdminActivity[]>([]);
}

public sealed record MembershipPackageCount(Guid? PackageId, string Name, int Count);
