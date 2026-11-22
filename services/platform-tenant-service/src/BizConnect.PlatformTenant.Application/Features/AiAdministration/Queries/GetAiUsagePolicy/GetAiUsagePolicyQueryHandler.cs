using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiUsagePolicy;
public sealed class GetAiUsagePolicyQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetAiUsagePolicyQuery, object>
{
    public Task<object> Handle(GetAiUsagePolicyQuery request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.UsagePolicy, null, null, null, request.Correlation, ct);
}
