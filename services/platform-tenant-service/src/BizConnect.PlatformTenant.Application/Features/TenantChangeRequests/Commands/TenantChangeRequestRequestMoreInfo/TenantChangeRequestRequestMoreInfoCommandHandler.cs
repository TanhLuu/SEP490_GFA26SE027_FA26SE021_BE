using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.TenantChangeRequestRequestMoreInfo;
public sealed class TenantChangeRequestRequestMoreInfoCommandHandler(ITenantChangeRequestStore repository, ICurrentAccount account, TimeProvider clock, ITenantOperationalGate operational) : IRequestHandler<TenantChangeRequestRequestMoreInfoCommand, TenantChangeRequestView>
{
    public Task<TenantChangeRequestView> Handle(TenantChangeRequestRequestMoreInfoCommand message, CancellationToken token)
    {
        Guid requestId = message.requestId;
        TenantChangeDecision input = message.input;
        CancellationToken ct = token;
        return DecideAsync(requestId, input, (request, _, _) =>
        {
            Require(request.Status == SUBMITTED, "INVALID_CHANGE_REQUEST_TRANSITION");
            request.Status = AWAITING_TENANT;
            request.DecisionReason = Reason(input.Reason);
        }, ct);
    }

    // ---------- Shared ----------
    private async Task<TenantChangeRequestView> DecideAsync(Guid requestId, TenantChangeDecision input, Action<TenantChangeRequest, ITenantChangeUnit, DateTimeOffset> decide, CancellationToken ct)
    {
        Platform();
        var located = await repository.FindAsync(requestId, ct) ?? throw new NotFoundException("Change request was not found.");
        return await WriteAsync(located.TenantId, false, async unit =>
        {
            var request = await unit.RequestAsync(requestId) ?? throw new NotFoundException("Change request was not found.");
            CheckVersion(request, input.Version);
            var now = clock.GetUtcNow();
            decide(request, unit, now);
            request.DecidedByAccountId = Actor;
            if (request.Status is APPROVED or REJECTED)
                request.DecidedAt = now;
            Touch(request);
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

    private void Platform()
    {
        if (!account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
    }

    private void Touch(TenantChangeRequest request)
    {
        request.UpdatedAt = clock.GetUtcNow();
        request.Version++;
    }
}
