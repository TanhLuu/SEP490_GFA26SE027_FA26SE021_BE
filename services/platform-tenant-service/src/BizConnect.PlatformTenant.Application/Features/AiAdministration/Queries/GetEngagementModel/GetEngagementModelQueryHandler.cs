using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetEngagementModel;
public sealed class GetEngagementModelQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetEngagementModelQuery, object>
{
    public Task<object> Handle(GetEngagementModelQuery request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.EngagementModel, null, null, null, request.Correlation, ct);
}
