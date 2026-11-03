using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.CompanySupport.Queries.CompanySupportList;
public sealed class CompanySupportListQueryHandler(IPlatformListStore lists, ICurrentAccount account) : IRequestHandler<CompanySupportListQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public Task<PagedResponse<SupportRequestListItemResponse>> Handle(CompanySupportListQuery message, CancellationToken token)
    {
        Guid companyId = message.companyId;
        int page = message.page;
        int pageSize = message.pageSize;
        CancellationToken ct = token;
        Owner(companyId);
        PagedListRules.Page(page, pageSize);
        return lists.GetCompanySupportRequestsAsync(companyId, page, pageSize, ct);
    }

    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }
}
