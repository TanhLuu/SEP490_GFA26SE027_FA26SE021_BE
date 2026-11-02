using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationSupport.Commands.AssociationSupportApply;
public sealed class AssociationSupportApplyCommandHandler(IAssociationSupportInbox inbox, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, MediatR.ISender usecases) : IRequestHandler<AssociationSupportApplyCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(AssociationSupportApplyCommand message, CancellationToken token)
    {
        Guid tenant = message.tenant;
        Guid id = message.id;
        string action = message.action;
        SupportReplyInput input = message.input;
        CancellationToken ct = token;
        await GetAsync(tenant, id, ct);
        var actor = Actor(tenant, true);
        if (action is not ("REPLY" or "RESOLVE") || input.ClientRequestId == Guid.Empty || input.Version < 0 || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 8000 || input.AttachmentIds is { Count: > 3 } || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count)
            throw new ApplicationValidationException("Invalid support reply.");
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.ApplySupportAction.ApplySupportActionCommand(null, id, actor, "AA", action, input, clock.GetUtcNow()), ct);
    }

    private Guid Actor(Guid tenant, bool write = false)
    {
        if (account.IsSuperAdmin || !account.Roles.Contains("ASSOCIATION_ADMIN"))
            throw new ForbiddenException("Association Admin is required.");
        access.EnsureTenantAccess(tenant, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
        return account.AccountId ?? throw new ForbiddenException("An authenticated administrator is required.");
    }

    private async Task<SupportRequestResponse> GetAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        Actor(tenant);
        return await inbox.GetAsync(tenant, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
}
