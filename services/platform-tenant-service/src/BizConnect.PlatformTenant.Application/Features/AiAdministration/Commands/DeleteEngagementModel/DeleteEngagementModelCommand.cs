using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteEngagementModel;
public sealed record DeleteEngagementModelCommand(Guid ModelId, string Correlation) : ICommand<object>;
