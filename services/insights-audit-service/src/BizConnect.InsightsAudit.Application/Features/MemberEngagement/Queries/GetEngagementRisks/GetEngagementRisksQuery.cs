using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementRisks;

public sealed record GetEngagementRisksQuery(Guid TenantId, int Page, int Size, EngagementQuery? Filter = null) : IQuery<EngagementDashboardPage>;
