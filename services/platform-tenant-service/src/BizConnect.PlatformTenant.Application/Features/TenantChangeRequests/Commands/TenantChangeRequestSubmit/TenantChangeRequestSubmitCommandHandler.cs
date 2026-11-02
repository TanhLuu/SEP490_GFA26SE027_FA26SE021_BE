using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeStatuses;
using static BizConnect.PlatformTenant.Domain.Enums.TenantChangeRequestStatus;
using static BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.TenantChangeRequestRules;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests.Commands.TenantChangeRequestSubmit;
public sealed class TenantChangeRequestSubmitCommandHandler(ITenantChangeRequestStore repository, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, ITenantOperationalGate operational) : IRequestHandler<TenantChangeRequestSubmitCommand, TenantChangeRequestView>
{
    public async Task<TenantChangeRequestView> Handle(TenantChangeRequestSubmitCommand message, CancellationToken token)
    {
        Guid tenantId = message.tenantId;
        Guid requestId = message.requestId;
        TenantChangeVersion input = message.input;
        CancellationToken ct = token;
        Association(tenantId, write: true);
        return await WriteAsync(tenantId, true, async unit =>
        {
            var request = await OwnedAsync(unit, tenantId, requestId, input.Version);
            Require(request.Status == AWAITING_TENANT, "INVALID_CHANGE_REQUEST_TRANSITION");
            Require(HasProposal(request), "CHANGE_REQUEST_EMPTY");
            // A legal name change needs evidence (the association's establishment decision or equivalent).
            Require(request.ProposedLegalName is null || await unit.AttachmentCountAsync(requestId) > 0, "LEGAL_CHANGE_DOCUMENT_REQUIRED");
            request.Status = SUBMITTED;
            request.SubmittedAt = clock.GetUtcNow();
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
