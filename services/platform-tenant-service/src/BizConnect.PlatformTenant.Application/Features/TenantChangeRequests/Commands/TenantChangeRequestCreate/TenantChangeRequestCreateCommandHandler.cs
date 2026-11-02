using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.TenantChangeRequestCreate;
public sealed class TenantChangeRequestCreateCommandHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, ITenantOperationalGate operational) : IRequestHandler<TenantChangeRequestCreateCommand, TenantChangeRequestView>
{
    public async Task<TenantChangeRequestView> Handle(TenantChangeRequestCreateCommand message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        TenantChangeRequestInput input = message.input;
        CancellationToken ct = token;
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            if (await unit.HasOpenRequestAsync())
                throw new ConflictException("The association already has an open change request.", "CHANGE_REQUEST_ALREADY_OPEN");
            var now = clock.GetUtcNow();
            var request = new TenantChangeRequest
            {
                RequestId = Guid.NewGuid(),
                TenantId = tenantId,
                Status = AWAITING_TENANT,
                RequestedByAccountId = Actor,
                CreatedAt = now,
                UpdatedAt = now,
                Version = 1
            };
            Propose(request, unit, input);
            unit.Add(request);
            return request;
        }, ct);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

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
}
