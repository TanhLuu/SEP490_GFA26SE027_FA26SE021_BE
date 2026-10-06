using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.Start;

public sealed class StartCommandHandler(ISupportService service)
    : IRequestHandler<StartCommand, SupportRequestResponse>
{
    public Task<SupportRequestResponse> Handle(StartCommand request, CancellationToken cancellationToken) =>
        service.StartAsync(request.RequestId, cancellationToken);
}
