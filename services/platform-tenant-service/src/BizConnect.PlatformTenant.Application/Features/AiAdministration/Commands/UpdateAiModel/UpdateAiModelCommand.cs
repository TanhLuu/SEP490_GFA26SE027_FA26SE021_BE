using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiModel;
public sealed record UpdateAiModelCommand(string ModelCode, AiModelRequest Request, string Correlation) : ICommand<object>;
