using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RefreshEngagementFlags;

/// <summary>
/// "Làm mới dữ liệu" of the whole association: re-reads every member's activity and reclassifies when the last evaluation
/// is older than <see cref="Domain.Rules.EngagementFlagRules.DataRefreshInterval"/>. Never generates the AI narrative.
/// </summary>
public sealed record RefreshEngagementFlagsCommand(Guid TenantId) : ICommand<EngagementRefreshResult>;
