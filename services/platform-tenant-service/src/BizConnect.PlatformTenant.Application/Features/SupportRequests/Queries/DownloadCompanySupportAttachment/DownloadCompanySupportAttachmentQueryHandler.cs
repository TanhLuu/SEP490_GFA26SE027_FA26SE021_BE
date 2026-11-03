using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.DownloadCompanySupportAttachment;
public sealed class DownloadCompanySupportAttachmentQueryHandler(ISupportRequestStore requests, ICurrentAccount account, SupportRequestsActions supportRequestsActions) : IRequestHandler<DownloadCompanySupportAttachmentQuery, SupportAttachmentFile>
{
    public async Task<SupportAttachmentFile> Handle(DownloadCompanySupportAttachmentQuery message, CancellationToken ct)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        Guid attachmentId = message.attachmentId;
        await OwnedAsync(companyId, requestId, ct);
        return await supportRequestsActions.ReadSupportAttachmentAsync(requestId, attachmentId, Owner(companyId), ct);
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
