using MediatR;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadCompanySupportAttachment;
public sealed class UploadCompanySupportAttachmentCommandHandler(ISupportRequestStore requests, ICurrentAccount account, TimeProvider clock, SupportRequestsActions supportRequestsActions) : IRequestHandler<UploadCompanySupportAttachmentCommand, SupportAttachmentView>
{
    public async Task<SupportAttachmentView> Handle(UploadCompanySupportAttachmentCommand message, CancellationToken ct)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        string name = message.name;
        string mediaType = message.mediaType;
        byte[] content = message.content;
        await OwnedAsync(companyId, requestId, ct);
        var file = SupportFiles.Normalize(new(name, mediaType, content));
        return await supportRequestsActions.UploadSupportAttachmentAsync(null, requestId, Owner(companyId), true, file.FileName, file.ContentType, file.Content, clock.GetUtcNow(), ct);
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
