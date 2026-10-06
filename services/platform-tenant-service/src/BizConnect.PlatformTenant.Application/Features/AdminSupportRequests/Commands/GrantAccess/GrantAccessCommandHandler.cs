using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.GrantAccess;

public sealed class GrantAccessCommandHandler(ISupportService service)
    : IRequestHandler<GrantAccessCommand, SupportAccessGrantResponse>
{
    public Task<SupportAccessGrantResponse> Handle(GrantAccessCommand request, CancellationToken cancellationToken) =>
        service.GrantAccessAsync(request.RequestId, request.Request, cancellationToken);
}
