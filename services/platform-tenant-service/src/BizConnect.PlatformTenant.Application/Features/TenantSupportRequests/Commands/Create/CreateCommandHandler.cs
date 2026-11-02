using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.Create;
public sealed class CreateCommandHandler(ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, MediatR.ISender usecases) : IRequestHandler<CreateCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(CreateCommand message, CancellationToken token)
    {
        Guid tenantId = message.TenantId;
        CreateSupportRequest request = message.Request;
        CancellationToken ct = token;
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform support workspace.");
        access.EnsureTenantAccess(tenantId, TenantPermissions.SupportCreate);
        if (request.RecipientTenantId is not null)
            throw new ApplicationValidationException("Association requests are sent to BizConnect.");
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.CreateSupportTicket.CreateSupportTicketCommand(tenantId, account.AccountId ?? throw new ForbiddenException("An authenticated account is required."), request, clock.GetUtcNow(), false), ct);
    }
}
