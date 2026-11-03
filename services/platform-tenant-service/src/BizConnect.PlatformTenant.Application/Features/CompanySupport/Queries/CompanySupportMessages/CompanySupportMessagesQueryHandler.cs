using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportMessages;
public sealed class CompanySupportMessagesQueryHandler(ISupportRequestStore requests, ISupportMessageStore conversation, ICurrentAccount account) : IRequestHandler<CompanySupportMessagesQuery, SupportMessagePage>
{
    public async Task<SupportMessagePage> Handle(CompanySupportMessagesQuery message, CancellationToken token)
    {
        Guid companyId = message.companyId;
        Guid requestId = message.requestId;
        int page = message.page;
        int size = message.size;
        CancellationToken ct = token;
        await OwnedAsync(companyId, requestId, ct);
        if (page is < 1 or > 10000 || size is < 1 or > 50)
            throw new ApplicationValidationException("Invalid message pagination.");
        return await conversation.MessagesAsync(requestId, page, size, ct);
    }

    private async Task<SupportRequestResponse> OwnedAsync(Guid companyId, Guid requestId, CancellationToken ct)
    {
        Owner(companyId);
        return await requests.GetCompanyRequestAsync(companyId, requestId, ct) ?? throw new NotFoundException($"SupportRequest '{requestId}' was not found.");
    }

    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }
}
