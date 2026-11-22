using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TestAiProviderConnection;
public sealed record TestAiProviderConnectionCommand(string ProviderCode, string Correlation) : ICommand<object>;
