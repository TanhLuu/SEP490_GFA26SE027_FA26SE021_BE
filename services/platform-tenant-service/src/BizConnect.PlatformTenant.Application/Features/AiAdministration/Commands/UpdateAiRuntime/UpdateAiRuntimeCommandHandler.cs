using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiRuntime;
public sealed class UpdateAiRuntimeCommandHandler(AiAdministrationActions actions) : IRequestHandler<UpdateAiRuntimeCommand, object>
{
    public Task<object> Handle(UpdateAiRuntimeCommand request, CancellationToken ct) =>
        actions.ExecuteAsync(AiAdminOperation.PutRuntime, null, null, request.Request, request.Correlation, ct);
}
