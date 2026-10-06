using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenantOperations.Commands.ExpireQuotaOverride;

public sealed class ExpireQuotaOverrideCommandHandler(ITenantOperationsService service)
    : IRequestHandler<ExpireQuotaOverrideCommand, TenantQuotaOverrideResponse>
{
    public Task<TenantQuotaOverrideResponse> Handle(ExpireQuotaOverrideCommand request, CancellationToken cancellationToken) =>
        service.ExpireQuotaOverrideAsync(request.TenantId, request.OverrideId, cancellationToken);
}
