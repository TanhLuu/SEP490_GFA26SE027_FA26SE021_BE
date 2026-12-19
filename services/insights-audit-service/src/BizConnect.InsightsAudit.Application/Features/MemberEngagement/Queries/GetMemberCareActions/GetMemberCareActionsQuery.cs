using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetMemberCareActions;

/// <summary>"Việc nên làm" of one member, from the owners' current records. Uses no AI allowance.</summary>
public sealed record GetMemberCareActionsQuery(Guid TenantId, Guid CompanyId) : IQuery<MemberCareActionsView>;
