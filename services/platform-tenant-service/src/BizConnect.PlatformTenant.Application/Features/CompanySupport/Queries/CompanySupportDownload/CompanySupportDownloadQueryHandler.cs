using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportDownload;
public sealed class CompanySupportDownloadQueryHandler(ISupportRequestStore requests, ICurrentAccount account, MediatR.ISender usecases) : IRequestHandler<CompanySupportDownloadQuery, SupportAttachmentFile>
{
    public async Task<SupportAttachmentFile> Handle(CompanySupportDownloadQuery message, CancellationToken token)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        Guid attachmentId = message.attachmentId;
        CancellationToken ct = token;
        await OwnedAsync(companyId, requestId, ct);
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.ReadSupportAttachment.ReadSupportAttachmentQuery(requestId, attachmentId, Owner(companyId)), ct);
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
