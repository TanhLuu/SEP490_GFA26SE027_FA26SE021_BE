using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAvailableAiModels;
public sealed class GetAvailableAiModelsQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetAvailableAiModelsQuery, object>
{
    public Task<object> Handle(GetAvailableAiModelsQuery request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.AvailableModels, request.ProviderCode, null, null, request.Correlation, ct);
}
