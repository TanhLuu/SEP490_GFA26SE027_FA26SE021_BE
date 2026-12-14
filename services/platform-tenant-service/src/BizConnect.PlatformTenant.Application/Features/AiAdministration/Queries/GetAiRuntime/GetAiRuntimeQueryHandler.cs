using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiRuntime;
public sealed class GetAiRuntimeQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetAiRuntimeQuery, object>
{
    public Task<object> Handle(GetAiRuntimeQuery request, CancellationToken ct) =>
        actions.ExecuteAsync(AiAdminOperation.Runtime, null, null, null, request.Correlation, ct);
}
