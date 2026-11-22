using MediatR;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;

using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRequests;
public sealed class GetCompanySupportRequestsQueryHandler(IPlatformListStore lists, ICurrentAccount account) : IRequestHandler<GetCompanySupportRequestsQuery, PagedResponse<SupportRequestListItemResponse>>
{
    public Task<PagedResponse<SupportRequestListItemResponse>> Handle(GetCompanySupportRequestsQuery message, CancellationToken ct)
    {
        Guid companyId = message.companyId;
        int page = message.page;
        int pageSize = message.pageSize;
        Owner(companyId);
        PaginationRules.Page(page, pageSize);
        return lists.GetCompanySupportRequestsAsync(companyId, page, pageSize, ct);
    }

    private Guid Owner(Guid companyId)
    {
        if (companyId == Guid.Empty || account.IsSuperAdmin || account.CompanyId != companyId || !account.Roles.Contains("BUSINESS_OWNER", StringComparer.OrdinalIgnoreCase))
            throw new ForbiddenException("The company owner is required.");
        return account.AccountId ?? throw new ForbiddenException("An authenticated account is required.");
    }
}
