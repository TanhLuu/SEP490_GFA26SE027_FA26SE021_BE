using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAdminSupportRequest;
public sealed class GetAdminSupportRequestQueryHandler(SupportRequestsActions actions) : IRequestHandler<GetAdminSupportRequestQuery, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(GetAdminSupportRequestQuery request, CancellationToken cancellationToken) => SupportRules.View(await actions.GetAdminSupportRequestAsync(request.RequestId, cancellationToken));
}
