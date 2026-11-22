using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Queries.GetEngagementSettings;

public sealed record GetEngagementSettingsQuery(Guid TenantId) : IQuery<EngagementTenantSettingsView>;
