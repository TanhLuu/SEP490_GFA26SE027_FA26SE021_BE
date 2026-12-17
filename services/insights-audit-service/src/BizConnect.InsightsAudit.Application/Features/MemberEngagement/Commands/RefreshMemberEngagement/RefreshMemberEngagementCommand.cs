using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshMemberEngagement;

/// <summary>"Làm mới dữ liệu" in a member's detail: refreshes that member only, at most every 30 seconds. No AI text.</summary>
public sealed record RefreshMemberEngagementCommand(Guid TenantId, Guid CompanyId) : ICommand<EngagementRefreshResult>;
