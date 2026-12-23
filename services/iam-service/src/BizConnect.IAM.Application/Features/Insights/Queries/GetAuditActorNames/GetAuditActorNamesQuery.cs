using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Insights.Queries.GetAuditActorNames;

/// <summary>Insights asks only for accounts already recorded in the audit log being read (it filters the ids first). Tenant null is
/// the platform-wide log, which only the Super Admin exports: platform administrators are then named too.</summary>
public sealed record GetAuditActorNamesQuery(Guid? Tenant, IReadOnlyCollection<Guid> Accounts) : IQuery<IReadOnlyList<AuditActorName>>;
