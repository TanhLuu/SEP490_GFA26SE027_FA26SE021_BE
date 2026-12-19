using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetEngagementSignals;

namespace BizConnect.B2BNetworking.Application.Features.Insights;

public sealed record InsightMetric(string Producer,string Code,Guid? TenantId,string DimensionType,Guid? DimensionId,string? DimensionLabel,decimal Value,DateTimeOffset PeriodStart,DateTimeOffset PeriodEnd,DateTimeOffset CapturedAt);

public sealed record InsightEvidence(Guid EventId,string Producer,string EventType,int PayloadVersion,Guid? TenantId,string Category,string Action,string ResourceType,Guid? ResourceId,string Result,Guid? ActorId,Guid? CorrelationId,DateTimeOffset OccurredAt);

public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items,Guid? Next);

/// <summary>Per-company engagement counts over one window. Codes name this owner's measurement points;
/// weights, caps and thresholds are policy data owned by Insights, never decided here.</summary>
public sealed record EngagementSignals(Guid TenantId,Guid CompanyId,DateTimeOffset WindowStart,DateTimeOffset WindowEnd,DateTimeOffset CapturedAt,IReadOnlyDictionary<string,decimal> Signals,Guid? MembershipId=null,IReadOnlyDictionary<string,bool>? Availability=null,EngagementCompanyContext? Context=null);

public sealed record EngagementCompanyContext(string? CompanyName,IReadOnlyList<string> Industries,int ActiveSellPosts);

public interface IInsightsReader {
 Task<IReadOnlyList<InsightMetric>> SnapshotAsync(Guid? tenant,DateTimeOffset start,DateTimeOffset end,CancellationToken ct);
 Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct);
}

/// <summary>
/// For the association's "việc nên làm": open business needs other members published to the association in the member's
/// industries (titles only, as members see them on the board) and how many open needs the member has itself.
/// </summary>
public sealed record PeerNeed(Guid Id,string Title,string NeedType,string? CompanyName,string Industry,DateTimeOffset? PublishedAt);
public sealed record MemberTradeOpportunities(Guid TenantId,Guid CompanyId,DateTimeOffset CapturedAt,int OwnActiveNeeds,IReadOnlyList<PeerNeed> PeerNeeds);
public interface IMemberTradeOpportunityReader { Task<MemberTradeOpportunities> ReadAsync(Queries.GetMemberTradeOpportunities.GetMemberTradeOpportunitiesQuery request,CancellationToken ct); }

public interface IEngagementSignalReader { Task<EngagementSignals> ReadAsync(GetEngagementSignalsQuery request,CancellationToken ct); }
