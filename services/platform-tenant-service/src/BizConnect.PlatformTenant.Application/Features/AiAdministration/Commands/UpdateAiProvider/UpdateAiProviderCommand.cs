using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiProvider;
public sealed record UpdateAiProviderCommand(string ProviderCode, AiProviderRequest Request, string Correlation) : ICommand<object>;
