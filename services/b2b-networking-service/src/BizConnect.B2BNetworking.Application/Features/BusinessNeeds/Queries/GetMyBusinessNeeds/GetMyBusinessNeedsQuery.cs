using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Domain.Enums;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetMyBusinessNeeds;

public sealed record GetMyBusinessNeedsQuery(Guid CompanyId, string? Status = null, string? NeedType = null,
    string? Keyword = null, int Page = 1, int PageSize = 20, Guid? ProductCategoryId = null) : IQuery<PagedResult<BusinessNeedView>>;
