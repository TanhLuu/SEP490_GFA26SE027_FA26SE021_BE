using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportConversations.Commands.SupportConversationApply;
public sealed class SupportConversationApplyCommandHandler(MediatR.IMediator support, ITenantAccessAuthorizer access, ICurrentAccount account, TimeProvider clock, MediatR.ISender usecases) : IRequestHandler<SupportConversationApplyCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(SupportConversationApplyCommand message, CancellationToken token)
    {
        Guid? tenant = message.tenant;
        Guid request = message.request;
        string action = message.action;
        SupportReplyInput input = message.input;
        CancellationToken ct = token;
        await AuthorizeAsync(tenant, request, true, ct);
        var allowed = tenant is null ? new[]
        {
            "REPLY",
            "RESOLVE"
        }

        : new[]
        {
            "REPLY",
            "REOPEN"
        };
        if (!allowed.Contains(action) || input.ClientRequestId == Guid.Empty || input.Version < 0 || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 8000 || input.AttachmentIds is { Count: > 3 } || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count)
            throw new ApplicationValidationException("Invalid support reply.");
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.ApplySupportAction.ApplySupportActionCommand(tenant, request, Actor, tenant is null ? "SA" : "AA", action, input, clock.GetUtcNow()), ct);
    }

    private Guid Actor => account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");

    private async Task AuthorizeAsync(Guid? tenant, Guid request, bool write, CancellationToken ct)
    {
        if (tenant is { } id)
        {
            if (account.IsSuperAdmin)
                throw new ForbiddenException("Use the platform support workspace.");
            access.EnsureTenantAccess(id, write ? TenantPermissions.SupportCreate : TenantPermissions.SupportRead);
            await support.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.GetById.GetByIdQuery(id, request), ct);
        }
        else
        {
            if (!account.IsSuperAdmin)
                throw new ForbiddenException("Super Admin is required.");
            await support.Send(new BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Queries.GetById.GetByIdQuery(request), ct);
        }
    }
}
