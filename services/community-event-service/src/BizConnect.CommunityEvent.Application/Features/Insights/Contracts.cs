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

/// <summary>
/// What the member can still take part in now, for the association's "việc nên làm": titles and dates of published events,
/// open surveys and votes only. No answers, ballots, attendees or other members leave this service.
/// </summary>
public sealed record MemberOpenItem(Guid Id, string Title, DateTimeOffset? StartsAt, DateTimeOffset? ClosesAt);
public sealed record MemberOpenOpportunities(Guid TenantId, Guid CompanyId, DateTimeOffset CapturedAt,
    IReadOnlyList<MemberOpenItem> Events, IReadOnlyList<MemberOpenItem> Surveys, IReadOnlyList<MemberOpenItem> Votes);
public interface IMemberOpportunityStore
{
    Task<MemberOpenOpportunities> ReadAsync(Queries.ReadMemberOpportunities.ReadMemberOpportunitiesQuery request, CancellationToken ct);
}

public sealed record EngagementSignalData(DateTimeOffset CapturedAt, int Attended, int Surveys, int Votes, int EventOpportunities, int SurveyOpportunities, int VotingOpportunities);
