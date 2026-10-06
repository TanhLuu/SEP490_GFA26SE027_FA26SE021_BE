using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.Resolve;

public sealed class ResolveCommandHandler(ISupportService service)
    : IRequestHandler<ResolveCommand, SupportRequestResponse>
{
    public Task<SupportRequestResponse> Handle(ResolveCommand request, CancellationToken cancellationToken) =>
        service.ResolveAsync(request.RequestId, cancellationToken);
}
