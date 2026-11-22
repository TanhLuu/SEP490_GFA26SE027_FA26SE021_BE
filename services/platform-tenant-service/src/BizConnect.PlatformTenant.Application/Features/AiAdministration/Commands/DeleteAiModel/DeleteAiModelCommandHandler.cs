using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteAiModel;
public sealed class DeleteAiModelCommandHandler(AiAdministrationActions actions) : IRequestHandler<DeleteAiModelCommand, object>
{
    public Task<object> Handle(DeleteAiModelCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.DeleteModel, request.ModelCode, null, request.Request, request.Correlation, ct);
}
