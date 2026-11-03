using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplyCompanySupportAction;
public sealed class ApplyCompanySupportActionCommandHandler(ISupportRequestStore requests, ICurrentAccount account, TimeProvider clock, SupportRequestsActions supportRequestsActions) : IRequestHandler<ApplyCompanySupportActionCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(ApplyCompanySupportActionCommand message, CancellationToken ct)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        string action = message.action;
        SupportReplyInput input = message.input;
        await OwnedAsync(companyId, requestId, ct);
        if (action is not ("REPLY" or "REOPEN") || input.ClientRequestId == Guid.Empty || input.Version < 0 || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 8000 || input.AttachmentIds is { Count: > 3 } || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count)
            throw new ApplicationValidationException("Invalid support reply.");
        return await supportRequestsActions.ApplySupportActionAsync(null, requestId, Owner(companyId), "BUSINESS", action, input, clock.GetUtcNow(), ct);
    }

    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }

    private async Task<SupportRequestData> OwnedAsync(Guid companyId, Guid requestId, CancellationToken ct)
    {
        Owner(companyId);
        return await requests.GetCompanyRequestAsync(companyId, requestId, ct) ?? throw new NotFoundException($"SupportRequest '{requestId}' was not found.");
    }
}
