using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.SetEngagementModelThreshold;
public sealed record SetEngagementModelThresholdCommand(Guid ModelId, AiEngagementThresholdRequest Request, string Correlation) : ICommand<object>;
