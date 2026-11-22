using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiModel;
public sealed record DeleteAiModelCommand(string ModelCode, AiModelConnectionRequest Request, string Correlation) : ICommand<object>;
