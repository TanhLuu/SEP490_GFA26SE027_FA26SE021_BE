using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportApply;
public sealed class CompanySupportApplyCommandHandler(ISupportRequestStore requests, ICurrentAccount account, TimeProvider clock, MediatR.ISender usecases) : IRequestHandler<CompanySupportApplyCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(CompanySupportApplyCommand message, CancellationToken token)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        string action = message.action;
        SupportReplyInput input = message.input;
        CancellationToken ct = token;
        await OwnedAsync(companyId, requestId, ct);
        if (action is not ("REPLY" or "REOPEN") || input.ClientRequestId == Guid.Empty || input.Version < 0 || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 8000 || input.AttachmentIds is { Count: > 3 } || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count)
            throw new ApplicationValidationException("Invalid support reply.");
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.ApplySupportAction.ApplySupportActionCommand(null, requestId, Owner(companyId), "BUSINESS", action, input, clock.GetUtcNow()), ct);
    }

    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }

    private async Task<SupportRequestResponse> OwnedAsync(Guid companyId, Guid requestId, CancellationToken ct)
    {
        Owner(companyId);
        return await requests.GetCompanyRequestAsync(companyId, requestId, ct) ?? throw new NotFoundException($"SupportRequest '{requestId}' was not found.");
    }
}
