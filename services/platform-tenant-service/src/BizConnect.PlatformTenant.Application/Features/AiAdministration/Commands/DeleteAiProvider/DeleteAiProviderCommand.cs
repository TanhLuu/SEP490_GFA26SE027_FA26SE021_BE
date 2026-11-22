using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;
public sealed record DeleteAiProviderCommand(string ProviderCode, string Correlation) : ICommand<object>;
