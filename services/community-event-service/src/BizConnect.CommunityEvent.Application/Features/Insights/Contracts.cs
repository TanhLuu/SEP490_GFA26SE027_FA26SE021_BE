using BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights;
public sealed record InsightEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion, Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId, string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt);
public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items, Guid? Next);
public sealed record InsightEvidenceSource(Guid Source, Guid ResourceId, DateTimeOffset At, Guid? Actor);
public interface IInsightsStore
{
    Task<IReadOnlyList<InsightEvidenceSource>> EventEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct);
    Task<IReadOnlyList<InsightEvidenceSource>> AttendanceEvidenceAsync(Guid tenant, Guid? after, int take, CancellationToken ct);
    /// <summary>Administrative changes of the association (news publication and deletion).</summary>
    Task<IReadOnlyList<Domain.Integration.AdminActivity>> AdminActivityAsync(Guid tenant, Guid? after, int take, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Domain.Integration.AdminActivity>>([]);
}

/// <summary>Distinct participation only; weights and caps belong to Insights.</summary>
public sealed record EngagementSignals(Guid TenantId, Guid CompanyId, DateTimeOffset WindowStart, DateTimeOffset WindowEnd, DateTimeOffset CapturedAt, IReadOnlyDictionary<string, decimal> Signals, Guid? MembershipId = null, IReadOnlyDictionary<string, bool>? Availability = null, IReadOnlyDictionary<string, decimal>? OpportunityCounts = null);
public sealed record EngagementMembershipPeriod(DateTimeOffset Start, DateTimeOffset End, Guid PackageId);
public interface IEngagementSignalStore
{
    Task<EngagementSignalData> ReadAsync(ReadEngagementSignalsQuery request, CancellationToken ct);
}

public sealed record EngagementSignalData(DateTimeOffset CapturedAt, int Attended, int Surveys, int Votes, int EventOpportunities, int SurveyOpportunities, int VotingOpportunities);

/// <summary>Something the association already offers that this member can still take part in.
/// <paramref name="At"/> is the start of an event, or the close of a survey or vote.</summary>
public sealed record OpenActivity(string Kind, string Title, DateTimeOffset? At);
public sealed record OpenActivities(Guid TenantId, Guid CompanyId, IReadOnlyList<OpenActivity> Items);
public interface IOpenActivityStore
{
    Task<IReadOnlyList<OpenActivity>> ReadAsync(Queries.ReadOpenActivities.ReadOpenActivitiesQuery request, CancellationToken ct);
}
