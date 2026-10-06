using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Queries.GetById;

public sealed class GetByIdQueryHandler(ISupportService service)
    : IRequestHandler<GetByIdQuery, SupportRequestResponse>
{
    public Task<SupportRequestResponse> Handle(GetByIdQuery request, CancellationToken cancellationToken) =>
        service.GetByIdAsync(request.RequestId, cancellationToken);
}
