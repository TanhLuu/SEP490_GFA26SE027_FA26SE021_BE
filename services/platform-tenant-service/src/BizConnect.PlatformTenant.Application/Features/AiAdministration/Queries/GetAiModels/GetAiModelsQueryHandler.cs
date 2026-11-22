using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiModels;
public sealed class GetAiModelsQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetAiModelsQuery, object>
{
    public Task<object> Handle(GetAiModelsQuery request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.Models, null, null, null, request.Correlation, ct);
}
