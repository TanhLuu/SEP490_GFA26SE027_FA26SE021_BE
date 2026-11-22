using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateTenantSupportRequest;
public sealed class CreateTenantSupportRequestCommandHandler(ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, SupportRequestsActions supportRequestsActions) : IRequestHandler<CreateTenantSupportRequestCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(CreateTenantSupportRequestCommand message, CancellationToken ct)
    {
        Guid tenantId = message.TenantId;
        CreateSupportRequest request = message.Request;
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform support workspace.");
        access.EnsureTenantAccess(tenantId, TenantPermissions.SupportCreate);
        if (request.RecipientTenantId is not null)
            throw new ApplicationValidationException("Association requests are sent to BizConnect.");
        return await supportRequestsActions.CreateSupportTicketAsync(tenantId, account.AccountId ?? throw new ForbiddenException("An authenticated account is required."), request, clock.GetUtcNow(), false, ct);
    }
}
