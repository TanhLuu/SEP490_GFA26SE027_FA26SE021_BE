using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.RevokeAccess;

public sealed class RevokeAccessCommandHandler(ISupportService service)
    : IRequestHandler<RevokeAccessCommand, SupportAccessGrantResponse>
{
    public Task<SupportAccessGrantResponse> Handle(RevokeAccessCommand request, CancellationToken cancellationToken) =>
        service.RevokeAccessAsync(request.RequestId, request.GrantId, cancellationToken);
}
