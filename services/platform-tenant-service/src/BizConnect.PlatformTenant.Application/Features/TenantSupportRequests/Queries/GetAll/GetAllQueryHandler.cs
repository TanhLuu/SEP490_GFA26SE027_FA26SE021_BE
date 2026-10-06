using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.GetAll;

public sealed class GetAllQueryHandler(ISupportService service)
    : IRequestHandler<GetAllQuery, IReadOnlyList<SupportRequestResponse>>
{
    public Task<IReadOnlyList<SupportRequestResponse>> Handle(GetAllQuery request, CancellationToken cancellationToken) =>
        service.GetTenantRequestsAsync(request.TenantId, cancellationToken);
}
