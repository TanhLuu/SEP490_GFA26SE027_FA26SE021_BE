using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;

public sealed record SearchCompaniesQuery(Guid TenantId, string? Keyword = null, Guid? IndustryId = null,
    int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<CompanyView>>;
