using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplyAssociationSupportAction;
public sealed class ApplyAssociationSupportActionCommandHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, SupportRequestsActions supportRequestsActions) : IRequestHandler<ApplyAssociationSupportActionCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(ApplyAssociationSupportActionCommand message, CancellationToken ct)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        string action = message.action;
        SupportReplyInput input = message.input;
        await GetAsync(tenant, id, ct);
        var actor = Actor(tenant, true);
        if (action is not ("REPLY" or "RESOLVE") || input.ClientRequestId == Guid.Empty || input.Version < 0 || string.IsNullOrWhiteSpace(input.Body) && action != "RESOLVE" || (input.Body?.Length ?? 0) > 8000 || input.AttachmentIds is { Count: > 3 } || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count)
            throw new ApplicationValidationException("Invalid support reply.");
        return await supportRequestsActions.ApplySupportActionAsync(null, id, actor, "AA", action, input, clock.GetUtcNow(), ct);
    }

    private Guid Actor(Guid tenant, bool write = false)
    {
        // The association answers through its admin or staff granted the support permission (checked next).
        if (account.IsSuperAdmin)
            throw new ForbiddenException("Use the platform support workspace.");
        access.EnsureTenantAccess(tenant, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
        return account.AccountId ?? throw new ForbiddenException("An authenticated administrator is required.");
    }

    private async Task<SupportRequestData> GetAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        Actor(tenant);
        return await inbox.GetAsync(tenant, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
}
