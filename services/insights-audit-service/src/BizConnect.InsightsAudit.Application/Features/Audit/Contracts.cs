using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Entities;

namespace BizConnect.InsightsAudit.Application.Features.Audit;

public sealed record AuditFilter(DateTimeOffset Start, DateTimeOffset End, string? Category = null,
    string? Action = null, string? ResourceType = null, Guid? ResourceId = null, Guid? ActorId = null,
    string? Result = null, Guid? CorrelationId = null, int Page = 1, int Size = 50, string? Search = null);
public sealed record AuditSynchronization(string Status, DateTimeOffset? LastSynchronizedAt);
// Authenticated owner adapters must construct this minimized envelope. Raw owner payloads
// are never accepted or persisted here. There is intentionally no public ingest endpoint.
public sealed record OwnerEvidence(Guid EventId, string Producer, string EventType, int PayloadVersion,
    Guid? TenantId, string Category, string Action, string ResourceType, Guid? ResourceId,
    string Result, Guid? ActorId, Guid? CorrelationId, DateTimeOffset OccurredAt, string? IpAddress = null);

/// <summary>Pulls fresh evidence from owner services before a search.</summary>
public interface IAuditRefresh
{
    Task<AuditSynchronization> RefreshAsync(Guid? tenant, CancellationToken ct);
}

public interface IAuditStore
{
    Task<PageResult<AuditEvent>> SearchAsync(Guid? tenant, AuditFilter filter, CancellationToken ct);
    /// <summary>Records a Super Admin action on association data in the audit trail.</summary>
    Task PrivilegedAsync(Guid actor, Guid? tenant, string action, Guid? resource, Guid? correlation, CancellationToken ct);
    Task<bool> IngestAsync(OwnerEvidence evidence, CancellationToken ct);
    /// <summary>Checks replayed evidence in one read, then ingests only new events with the usual locks.</summary>
    Task<int> IngestBatchAsync(IReadOnlyList<OwnerEvidence> evidence, CancellationToken ct);
}

/// <summary>Who performed audited actions of one association: PLATFORM (a platform administrator, never named) or ACCOUNT
/// with its display name. Only accounts recorded in that association's audit log are looked up.</summary>
public sealed record AuditActorLabel(Guid AccountId, string Kind, string? DisplayName);

public interface IAuditActorNames
{
    Task<IReadOnlyList<AuditActorLabel>> ReadAsync(Guid tenant, IReadOnlyCollection<Guid> accounts, CancellationToken ct);
}
