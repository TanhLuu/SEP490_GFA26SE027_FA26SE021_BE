using BizConnect.IAM.Application.Features.Insights.Queries.GetEngagementSignals;

namespace BizConnect.IAM.Application.Features.Insights;

public sealed record InsightEvidence(Guid EventId,string Producer,string EventType,int PayloadVersion,Guid? TenantId,string Category,string Action,string ResourceType,Guid? ResourceId,string Result,Guid? ActorId,Guid? CorrelationId,DateTimeOffset OccurredAt);

public sealed record InsightEvidencePage(IReadOnlyList<InsightEvidence> Items,Guid? Next);

/// <summary>Per-company engagement counts over one window. Codes name this owner's measurement points;
/// weights, caps and thresholds are policy data owned by Insights, never decided here.</summary>
public sealed record EngagementSignals(Guid TenantId,Guid CompanyId,DateTimeOffset WindowStart,DateTimeOffset WindowEnd,DateTimeOffset CapturedAt,IReadOnlyDictionary<string,decimal> Signals,Guid? MembershipId=null);

/// <summary>Current association administrators of a tenant, for engagement-risk notices; account ids only.</summary>
public sealed record TenantAdministrators(Guid TenantId,IReadOnlyList<Guid> AccountIds);

/// <summary>Who performed an audited action, for the reader of an activity log. An association sees a platform administrator
/// as PLATFORM without a name; any other account by its display name. Unknown ids are left out.</summary>
public sealed record AuditActorName(Guid AccountId,string Kind,string? DisplayName);

public interface IInsightsReader {
 Task<InsightEvidencePage> EvidenceAsync(Guid? tenant,string channel,Guid? after,int size,CancellationToken ct);
}

public interface IEngagementSignalReader { Task<EngagementSignals> ReadAsync(GetEngagementSignalsQuery request,CancellationToken ct); }

public interface ITenantAdministratorReader { Task<TenantAdministrators> ReadAsync(Guid tenant,CancellationToken ct); }

public interface IAuditActorNameReader { Task<IReadOnlyList<AuditActorName>> ReadAsync(IReadOnlyCollection<Guid> accounts,bool namePlatform,CancellationToken ct); }
