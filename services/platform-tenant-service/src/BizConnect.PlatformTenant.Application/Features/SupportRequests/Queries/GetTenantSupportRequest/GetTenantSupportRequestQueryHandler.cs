using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetTenantSupportRequest;
public sealed class GetTenantSupportRequestQueryHandler(SupportRequestsActions actions) : IRequestHandler<GetTenantSupportRequestQuery, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(GetTenantSupportRequestQuery request, CancellationToken cancellationToken) => SupportRules.View(await actions.GetTenantSupportRequestAsync(request.TenantId, request.RequestId, cancellationToken));
}
