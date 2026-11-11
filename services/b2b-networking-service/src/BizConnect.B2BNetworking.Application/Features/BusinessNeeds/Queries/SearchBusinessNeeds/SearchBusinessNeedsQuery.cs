using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;

public sealed record SearchBusinessNeedsQuery(Guid TenantId, string? Keyword = null, string? NeedType = null,
    Guid? CompanyId = null, int Page = 1, int PageSize = 20, Guid? ProductCategoryId = null) : IQuery<PagedResult<BusinessNeedView>>;
