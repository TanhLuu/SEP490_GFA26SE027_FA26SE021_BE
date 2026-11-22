using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.ActivateEngagementModel;
public sealed class ActivateEngagementModelCommandHandler(AiAdministrationActions actions) : IRequestHandler<ActivateEngagementModelCommand, object>
{
    public Task<object> Handle(ActivateEngagementModelCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.ActivateEngagementModel, request.ModelId.ToString("D"), null, null, request.Correlation, ct);
}
