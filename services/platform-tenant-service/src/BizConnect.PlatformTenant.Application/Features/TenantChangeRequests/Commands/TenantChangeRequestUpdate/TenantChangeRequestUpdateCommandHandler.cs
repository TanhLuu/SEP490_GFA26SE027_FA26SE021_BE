using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.TenantChangeRequestUpdate;
public sealed class TenantChangeRequestUpdateCommandHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, ITenantOperationalGate operational) : IRequestHandler<TenantChangeRequestUpdateCommand, TenantChangeRequestView>
{
    public async Task<TenantChangeRequestView> Handle(TenantChangeRequestUpdateCommand message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        Guid requestId = message.requestId;
        BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestUpdate input = message.input;
        CancellationToken ct = token;
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, input.Version);
            Require(request.Status == AWAITING_TENANT, "CHANGE_REQUEST_NOT_EDITABLE");
            Propose(request, unit, input);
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
