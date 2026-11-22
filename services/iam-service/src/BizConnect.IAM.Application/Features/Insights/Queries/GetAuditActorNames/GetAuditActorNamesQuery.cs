using BizConnect.IAM.Application.Abstractions.Messaging;

namespace BizConnect.IAM.Application.Features.Insights.Queries.GetAuditActorNames;

/// <summary>Insights asks only for accounts already recorded in this tenant's audit log (it filters the ids first).</summary>
public sealed record GetAuditActorNamesQuery(Guid Tenant, IReadOnlyCollection<Guid> Accounts) : IQuery<IReadOnlyList<AuditActorName>>;
