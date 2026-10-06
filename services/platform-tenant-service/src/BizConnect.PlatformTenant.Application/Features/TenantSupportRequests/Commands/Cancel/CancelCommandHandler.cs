using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.Cancel;

public sealed class CancelCommandHandler(ISupportService service)
    : IRequestHandler<CancelCommand, SupportRequestResponse>
{
    public Task<SupportRequestResponse> Handle(CancelCommand request, CancellationToken cancellationToken) =>
        service.CancelAsync(request.TenantId, request.RequestId, cancellationToken);
}
