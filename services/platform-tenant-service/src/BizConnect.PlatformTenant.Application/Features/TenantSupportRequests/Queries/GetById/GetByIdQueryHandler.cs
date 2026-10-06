using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.GetById;

public sealed class GetByIdQueryHandler(ISupportService service)
    : IRequestHandler<GetByIdQuery, SupportRequestResponse>
{
    public Task<SupportRequestResponse> Handle(GetByIdQuery request, CancellationToken cancellationToken) =>
        service.GetTenantRequestAsync(request.TenantId, request.RequestId, cancellationToken);
}
