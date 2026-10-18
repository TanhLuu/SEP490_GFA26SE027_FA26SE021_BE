using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Support;

/// <summary>
/// Business owners asking the platform for help (for example about a suspension). Same workflow, conversation and
/// images as association requests, scoped to the company IAM confirmed for this request instead of a tenant.
/// </summary>
public sealed class CompanySupportService(ISupportRepository requests, ISupportConversationRepository conversation,
    IPlatformListQueries lists, ICurrentAccount account, TimeProvider clock, ICompanySupportRelations relations, IAssociationSupportInbox inbox)
{
    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId
            || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }

    private async Task<SupportRequestResponse> OwnedAsync(Guid companyId, Guid requestId, CancellationToken ct)
    {
        Owner(companyId);
        return await requests.GetCompanyRequestAsync(companyId, requestId, ct)
            ?? throw new NotFoundException($"SupportRequest '{requestId}' was not found.");
    }

    public async Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(Guid companyId, CancellationToken ct)
    {
        Owner(companyId);
        return await inbox.RecipientsAsync(await relations.TenantIdsAsync(companyId, ct), ct);
    }
    public async Task<SupportRequestResponse> CreateAsync(Guid companyId, CreateSupportRequest request, CancellationToken ct)
    {
        var owner = Owner(companyId);
        if (request.RecipientTenantId is { } tenant && !(await RecipientsAsync(companyId, ct)).Any(x => x.TenantId == tenant))
            throw new ForbiddenException("The company has no support relationship with this association.");
        return await requests.CreateForCompanyAsync(companyId, owner, request, clock.GetUtcNow(), ct);
    }

    public Task<SupportRequestResponse> GetAsync(Guid companyId, Guid requestId, CancellationToken ct) => OwnedAsync(companyId, requestId, ct);

    public Task<PagedResponse<SupportRequestListItemResponse>> ListAsync(Guid companyId, int page, int pageSize, CancellationToken ct)
    {
        Owner(companyId);
        return lists.GetCompanySupportRequestsAsync(companyId, page, pageSize, ct);
    }

    public async Task<SupportRequestResponse> CancelAsync(Guid companyId, Guid requestId, CancellationToken ct)
    {
        await OwnedAsync(companyId, requestId, ct);
        return await conversation.CancelAsync(null, requestId, Owner(companyId), "BUSINESS", clock.GetUtcNow(), ct);
    }

    public async Task<SupportMessagePage> MessagesAsync(Guid companyId, Guid requestId, int page, int size, CancellationToken ct)
    {
        await OwnedAsync(companyId, requestId, ct);
        if (page is < 1 or > 10000 || size is < 1 or > 50) throw new ApplicationValidationException("Invalid message pagination.");
        return await conversation.MessagesAsync(requestId, page, size, ct);
    }

    public async Task<SupportRequestResponse> ApplyAsync(Guid companyId, Guid requestId, string action, SupportReplyInput input, CancellationToken ct)
    {
        await OwnedAsync(companyId, requestId, ct);
        if (action is not ("REPLY" or "REOPEN" or "CONFIRM") || input.ClientRequestId == Guid.Empty || input.Version < 0
            || string.IsNullOrWhiteSpace(input.Body) || input.Body.Length > 8000
            || input.AttachmentIds is { Count: > 3 } || input.AttachmentIds?.Distinct().Count() != input.AttachmentIds?.Count)
            throw new ApplicationValidationException("Invalid support reply.");
        return await conversation.ApplyAsync(null, requestId, Owner(companyId), "BUSINESS", action, input, clock.GetUtcNow(), ct);
    }

    public async Task<SupportAttachmentView> UploadAsync(Guid companyId, Guid requestId, string name, string mediaType, byte[] content, CancellationToken ct)
    {
        await OwnedAsync(companyId, requestId, ct);
        if (content.Length is < 12 or > 2097152 || string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl)
            || !SupportImages.Valid(mediaType, content))
            throw new ApplicationValidationException("Only PNG, JPEG and WebP images up to 2 MB are accepted.");
        return await conversation.UploadAsync(null, requestId, Owner(companyId), true, Path.GetFileName(name.Replace('\\', '/')),
            mediaType, content, clock.GetUtcNow(), ct);
    }

    public async Task<SupportAttachmentFile> DownloadAsync(Guid companyId, Guid requestId, Guid attachmentId, CancellationToken ct)
    {
        await OwnedAsync(companyId, requestId, ct);
        return await conversation.DownloadAsync(requestId, attachmentId, Owner(companyId), ct);
    }
}

public static class SupportImages
{
    public static bool Valid(string mediaType, byte[] content) => content.Length >= 12 && mediaType switch
    {
        "image/png" => content.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        "image/jpeg" => content[0] == 255 && content[1] == 216 && content[2] == 255,
        "image/webp" => content.AsSpan(0, 4).SequenceEqual("RIFF"u8) && content.AsSpan(8, 4).SequenceEqual("WEBP"u8),
        _ => false
    };
}
