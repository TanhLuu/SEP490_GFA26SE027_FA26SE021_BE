using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiModelConnection;
public sealed record TestAiModelConnectionCommand(string ModelCode, AiModelConnectionRequest Request, string Correlation) : ICommand<object>;
