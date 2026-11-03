using MediatR;
using BizConnect.PlatformTenant.Domain.Entities;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.CancelTenantChangeRequest;
public sealed class CancelTenantChangeRequestCommandHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, ITenantOperationalGate operational) : IRequestHandler<CancelTenantChangeRequestCommand, TenantChangeRequestView>
{
    public async Task<TenantChangeRequestView> Handle(CancelTenantChangeRequestCommand message, CancellationToken ct)
    {
        Guid tenantId = message.tenantId;
        Guid requestId = message.requestId;
        TenantChangeVersion input = message.input;
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, input.Version);
            Require(Open.Contains(request.Status), "INVALID_CHANGE_REQUEST_TRANSITION");
            request.Status = CANCELLED;
            Touch(request);
            return request;
        }, ct);
    }

    private async Task<TenantChangeRequestView> WriteAsync(Guid tenantId, bool requireOperational, Func<ITenantChangeUnit, Task<TenantChangeRequest>> work, CancellationToken ct)
    {
        var request = await repository.WriteAsync(tenantId, () => requireOperational ? operational.EnsureAsync(tenantId, clock.GetUtcNow(), ct) : Task.CompletedTask, unit =>
        {
            if (unit is null)
                throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            if (unit.Profile is null)
                throw new NotFoundException("Tenant profile was not found.");
            return work(unit);
        }, ct);
        return new(request, await repository.CurrentAsync(tenantId, tenant => TenantChangeReadRules.Current(tenantId, tenant), ct), await repository.AttachmentsAsync(request, ct));
    }

    private void Association(Guid tenantId, bool write)
    {
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform workspace.");
        access.EnsureTenantAccess(tenantId, write ? TenantPermissions.ProfileUpdate : TenantPermissions.ProfileRead);
    }

    private void Touch(TenantChangeRequest request)
    {
        request.UpdatedAt = clock.GetUtcNow();
        request.Version++;
    }
}
