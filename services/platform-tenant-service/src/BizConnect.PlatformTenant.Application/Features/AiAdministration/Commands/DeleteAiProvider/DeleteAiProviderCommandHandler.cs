using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiProvider;
public sealed class DeleteAiProviderCommandHandler(AiAdministrationActions actions) : IRequestHandler<DeleteAiProviderCommand, object>
{
    public Task<object> Handle(DeleteAiProviderCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.DeleteProvider, request.ProviderCode, null, new { }, request.Correlation, ct);
}
