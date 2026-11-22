using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Commands.UpdateAiUsagePolicy;
public sealed class UpdateAiUsagePolicyCommandHandler(AiAdministrationActions actions) : IRequestHandler<UpdateAiUsagePolicyCommand, object>
{
    public Task<object> Handle(UpdateAiUsagePolicyCommand request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.PutUsagePolicy, null, null, request.Request, request.Correlation, ct);
}
