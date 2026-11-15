using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.Audit.Queries.GetAuditActors;

/// <summary>Names for the "performed by" column of an association's activity log.</summary>
public sealed record GetAuditActorsQuery(Guid TenantId, IReadOnlyCollection<Guid> Accounts) : IQuery<IReadOnlyList<AuditActorLabel>>;
