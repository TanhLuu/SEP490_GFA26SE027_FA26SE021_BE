using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiModel;
public sealed class UpdateAiModelCommandHandler(AiAdministrationActions actions) : IRequestHandler<UpdateAiModelCommand, object>
{
    public Task<object> Handle(UpdateAiModelCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.PutModel, request.ModelCode, null, request.Request, request.Correlation, ct);
}
