using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.Create;

public sealed class CreateCommandHandler(ISupportService service)
    : IRequestHandler<CreateCommand, SupportRequestResponse>
{
    public Task<SupportRequestResponse> Handle(CreateCommand request, CancellationToken cancellationToken) =>
        service.CreateAsync(request.TenantId, request.Request, cancellationToken);
}
