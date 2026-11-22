using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetEngagementModels;
public sealed class GetEngagementModelsQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetEngagementModelsQuery, object>
{
    public Task<object> Handle(GetEngagementModelsQuery request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.EngagementModels, null, null, null, request.Correlation, ct);
}
