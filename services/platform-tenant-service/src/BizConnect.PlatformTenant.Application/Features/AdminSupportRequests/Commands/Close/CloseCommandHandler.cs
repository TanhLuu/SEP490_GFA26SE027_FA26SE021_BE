using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.Close;

public sealed class CloseCommandHandler(ISupportService service)
    : IRequestHandler<CloseCommand, SupportRequestResponse>
{
    public Task<SupportRequestResponse> Handle(CloseCommand request, CancellationToken cancellationToken) =>
        service.CloseAsync(request.RequestId, cancellationToken);
}
