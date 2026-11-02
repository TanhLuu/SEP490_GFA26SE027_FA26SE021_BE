using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Commands.CompanySupportUpload;
public sealed class CompanySupportUploadCommandHandler(ISupportRequestStore requests, ICurrentAccount account, TimeProvider clock, MediatR.ISender usecases) : IRequestHandler<CompanySupportUploadCommand, SupportAttachmentView>
{
    public async Task<SupportAttachmentView> Handle(CompanySupportUploadCommand message, CancellationToken token)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        string name = message.name;
        string mediaType = message.mediaType;
        byte[] content = message.content;
        CancellationToken ct = token;
        await OwnedAsync(companyId, requestId, ct);
        var file = SupportFiles.Normalize(new(name, mediaType, content));
        return await usecases.Send(new BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.UploadSupportAttachment.UploadSupportAttachmentCommand(null, requestId, Owner(companyId), true, file.FileName, file.ContentType, file.Content, clock.GetUtcNow()), ct);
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
