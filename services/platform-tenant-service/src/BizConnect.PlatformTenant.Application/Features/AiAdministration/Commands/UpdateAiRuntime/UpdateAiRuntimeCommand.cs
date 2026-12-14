using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiRuntime;
public sealed record UpdateAiRuntimeCommand(AiRuntimeSelectionRequest Request, string Correlation) : IRequest<object>;
