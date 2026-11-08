using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TrainEngagementModel;
public sealed record TrainEngagementModelCommand(AiEngagementTrainRequest Request, string Correlation) : ICommand<object>;
