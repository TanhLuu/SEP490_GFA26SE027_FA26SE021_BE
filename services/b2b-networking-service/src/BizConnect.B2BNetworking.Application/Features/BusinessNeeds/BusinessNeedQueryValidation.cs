using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds;

public static class BusinessNeedQueryValidation
{
    public static void Validate(string? keyword, string? needType, int page, int pageSize, string? status = null)
    {
        _ = new Pagination(page, pageSize).Offset;
        if (keyword?.Length > 200 || needType is not null && !DomainEnum.TryParse<NeedType>(needType, out _) ||
            status is not null && !DomainEnum.TryParse<BusinessNeedStatus>(status, out _))
            throw new RequestFailure(400, "INVALID_NEED_SEARCH_FILTER");
    }
}
