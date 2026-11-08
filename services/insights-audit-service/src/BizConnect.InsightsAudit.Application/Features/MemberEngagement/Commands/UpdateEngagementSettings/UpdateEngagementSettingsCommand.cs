using BizConnect.InsightsAudit.Application.Abstractions.Messaging;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.UpdateEngagementSettings;

public sealed record UpdateEngagementSettingsCommand(Guid TenantId, EngagementTenantSettingsChange Change) : ICommand<EngagementTenantSettingsView>;
