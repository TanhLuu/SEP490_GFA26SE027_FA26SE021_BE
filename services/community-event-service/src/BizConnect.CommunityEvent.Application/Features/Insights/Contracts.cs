using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights;
public sealed record InsightMetric(string Producer, string Code, Guid? TenantId, string DimensionType, Guid? DimensionId, string? DimensionLabel, decimal Value, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset CapturedAt);
public sealed record InsightEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion, Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId, string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items, Guid? Next);
public sealed record InsightEvidenceSource(Guid Source, Guid ResourceId, DateTimeOffset At, Guid? Actor);
public interface IInsightsStore
{
    Task<T> InSnapshotAsync<T>(Func<DateTimeOffset, Task<T>> read, CancellationToken ct);
    Task<int> CreatedEventsAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
    Task<int> RecordedAttendanceAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
    Task<int> SurveyResponsesAsync(Guid tenant, DateTimeOffset start, DateTimeOffset end, CancellationToken ct);
    Task<int> TotalEventsAsync(Guid tenant, CancellationToken ct);
    Task<int> ConfirmedRegistrationsAsync(Guid tenant, CancellationToken ct);
    Task<int> PublishedArticlesAsync(Guid tenant, CancellationToken ct);
    Task<IReadOnlyList<InsightEvidenceSource>> EventEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct);
    Task<IReadOnlyList<InsightEvidenceSource>> AttendanceEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct);
}

/// <summary>Distinct participation only; weights and caps belong to Insights.</summary>
public sealed record EngagementSignals(Guid TenantId, Guid CompanyId, DateTimeOffset WindowStart, DateTimeOffset WindowEnd, DateTimeOffset CapturedAt, IReadOnlyDictionary<string, decimal> Signals, Guid? MembershipId = null, IReadOnlyDictionary<string, bool>? Availability = null, IReadOnlyDictionary<string, decimal>? OpportunityCounts = null);
public sealed record EngagementMembershipPeriod(DateTimeOffset Start, DateTimeOffset End, Guid PackageId);
public interface IEngagementSignalStore
{
    Task<EngagementSignalData> ReadAsync(ReadEngagementSignalsQuery request, CancellationToken ct);
}

public sealed record EngagementSignalData(DateTimeOffset CapturedAt, int Attended, int Surveys, int Votes, int EventOpportunities, int SurveyOpportunities, int VotingOpportunities);
