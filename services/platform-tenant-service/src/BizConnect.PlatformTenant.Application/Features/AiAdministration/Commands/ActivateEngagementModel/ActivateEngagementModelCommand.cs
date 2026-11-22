using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.ActivateEngagementModel;
public sealed record ActivateEngagementModelCommand(Guid ModelId, string Correlation) : ICommand<object>;
