using MediatR;
using BizConnect.PlatformTenant.Domain.Entities;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;

using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.RequestTenantChangeInformation;
public sealed class RequestTenantChangeInformationCommandHandler(ITenantChangeRequestStore repository, ICurrentAccount account, TimeProvider clock, ITenantOperationalGate operational) : IRequestHandler<RequestTenantChangeInformationCommand, TenantChangeRequestView>
{
    public Task<TenantChangeRequestView> Handle(RequestTenantChangeInformationCommand message, CancellationToken ct)
    {
        Guid requestId = message.requestId;
        TenantChangeDecision input = message.input;
        return DecideAsync(requestId, input, (request, unit, now) =>
        {
            Require(request.Status == SUBMITTED, "INVALID_CHANGE_REQUEST_TRANSITION");
            request.Status = AWAITING_TENANT;
            request.DecisionReason = Reason(input.Reason);
            unit.Add(TenantChangeNotice.Create(request, now));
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
