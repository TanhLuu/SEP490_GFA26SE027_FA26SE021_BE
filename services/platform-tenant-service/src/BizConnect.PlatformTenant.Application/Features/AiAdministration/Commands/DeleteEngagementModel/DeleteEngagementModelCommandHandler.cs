using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.DeleteEngagementModel;
public sealed class DeleteEngagementModelCommandHandler(AiAdministrationActions actions) : IRequestHandler<DeleteEngagementModelCommand, object>
{
    public Task<object> Handle(DeleteEngagementModelCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.DeleteEngagementModel, request.ModelId.ToString("D"), null, null, request.Correlation, ct);
}
