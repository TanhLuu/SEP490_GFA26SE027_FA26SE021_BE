using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.SetEngagementModelThreshold;
public sealed class SetEngagementModelThresholdCommandHandler(AiAdministrationActions actions) : IRequestHandler<SetEngagementModelThresholdCommand, object>
{
    public Task<object> Handle(SetEngagementModelThresholdCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.SetEngagementModelThreshold, request.ModelId.ToString("D"), null, request.Request, request.Correlation, ct);
}
