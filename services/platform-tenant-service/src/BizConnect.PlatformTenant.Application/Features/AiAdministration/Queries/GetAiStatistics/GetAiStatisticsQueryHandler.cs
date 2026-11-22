using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiStatistics;
public sealed class GetAiStatisticsQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetAiStatisticsQuery, object>
{
    public Task<object> Handle(GetAiStatisticsQuery request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.Statistics, null, null, null, request.Correlation, ct);
}
