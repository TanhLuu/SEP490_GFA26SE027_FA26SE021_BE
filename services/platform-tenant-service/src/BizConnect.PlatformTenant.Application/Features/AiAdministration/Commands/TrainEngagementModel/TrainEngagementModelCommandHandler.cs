using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.TrainEngagementModel;
public sealed class TrainEngagementModelCommandHandler(AiAdministrationActions actions) : IRequestHandler<TrainEngagementModelCommand, object>
{
    public Task<object> Handle(TrainEngagementModelCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.TrainEngagementModel, null, null, request.Request, request.Correlation, ct);
}
