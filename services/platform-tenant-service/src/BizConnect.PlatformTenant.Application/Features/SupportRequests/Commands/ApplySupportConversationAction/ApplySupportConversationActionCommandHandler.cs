using MediatR;

using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction;
public sealed class ApplySupportConversationActionCommandHandler(ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, SupportRequestsActions supportRequestsActions) : IRequestHandler<ApplySupportConversationActionCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(ApplySupportConversationActionCommand message, CancellationToken ct)
    {
        Guid? tenant = message.tenant;
        Guid request = message.request;
        string action = message.action;
        SupportReplyInput input = message.input;
        await AuthorizeAsync(tenant, request, true, ct);
        var allowed = tenant is null ? new[]
        {
            "REPLY",
            "RESOLVE"
        }

        : new[]
        {
            "REPLY"
        };
        if (!allowed.Contains(action) || input.ClientRequestId == Guid.Empty || input.Version < 0 || string.IsNullOrWhiteSpace(input.Body) && action != "RESOLVE" || (input.Body?.Length ?? 0) > 8000 || input.AttachmentIds is { Count: > 3 } || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count)
            throw new ApplicationValidationException("Invalid support reply.");
        return await supportRequestsActions.ApplySupportActionAsync(tenant, request, Actor, tenant is null ? "SA" : "AA", action, input, clock.GetUtcNow(), ct);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    private async Task AuthorizeAsync(Guid? tenant, Guid request, bool write, CancellationToken ct)
    {
        if (tenant is { } id)
        {
            if (account.IsSuperAdmin)
                throw new ForbiddenException("Use the platform support workspace.");
            access.EnsureTenantAccess(id, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
            await supportRequestsActions.GetTenantSupportRequestAsync(id, request, ct);
        }
        else
        {
            if (!account.IsSuperAdmin)
                throw new ForbiddenException("Super Admin is required.");
            await supportRequestsActions.GetAdminSupportRequestAsync(request, ct);
        }
    }
}
