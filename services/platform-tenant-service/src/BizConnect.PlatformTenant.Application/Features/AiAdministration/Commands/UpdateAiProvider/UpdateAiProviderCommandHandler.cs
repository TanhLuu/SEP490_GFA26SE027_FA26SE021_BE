using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiProvider;
public sealed class UpdateAiProviderCommandHandler(AiAdministrationActions actions) : IRequestHandler<UpdateAiProviderCommand, object>
{
    public Task<object> Handle(UpdateAiProviderCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.PutProvider, request.ProviderCode, null, request.Request, request.Correlation, ct);
}
