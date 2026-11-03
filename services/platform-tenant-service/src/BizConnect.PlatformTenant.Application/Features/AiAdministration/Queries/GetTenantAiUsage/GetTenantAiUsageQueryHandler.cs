using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetTenantAiUsage;
public sealed class GetTenantAiUsageQueryHandler(AiAdministrationActions actions) : IRequestHandler<GetTenantAiUsageQuery, object>
{
    public Task<object> Handle(GetTenantAiUsageQuery request, CancellationToken ct) => actions.ExecuteAsync(AiAdminOperation.TenantUsage, null, request.TenantId, null, request.Correlation, ct);
}
