using BizConnect.B2BNetworking.Application.Abstractions.Messaging;
using BizConnect.B2BNetworking.Application.Features.Directory;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.ListProductCategories;
public sealed record ListProductCategoriesQuery(string? Search = null, bool? Active = null, Guid? ParentId = null,
    bool RootsOnly = false, int Page = 1, int PageSize = 20) : IQuery<PagedResult<ProductCategoryItem>>, IPackageExemptRequest;
