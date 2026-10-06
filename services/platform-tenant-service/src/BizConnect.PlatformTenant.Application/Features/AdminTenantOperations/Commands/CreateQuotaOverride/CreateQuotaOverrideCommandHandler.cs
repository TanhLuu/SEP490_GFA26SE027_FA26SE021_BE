using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.CreateQuotaOverride;

public sealed class CreateQuotaOverrideCommandHandler(ITenantOperationsService service)
    : IRequestHandler<CreateQuotaOverrideCommand, TenantQuotaOverrideResponse>
{
    public Task<TenantQuotaOverrideResponse> Handle(CreateQuotaOverrideCommand request, CancellationToken cancellationToken) =>
        service.CreateQuotaOverrideAsync(request.TenantId, request.Request, cancellationToken);
}
