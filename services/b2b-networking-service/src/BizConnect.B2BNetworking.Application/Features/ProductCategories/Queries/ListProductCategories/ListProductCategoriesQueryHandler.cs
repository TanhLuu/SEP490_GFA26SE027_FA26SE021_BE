using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.ListProductCategories;
public sealed class ListProductCategoriesQueryHandler(IProductCategoryStore repository, ICurrentActor actor)
    : IRequestHandler<ListProductCategoriesQuery, PagedResult<ProductCategoryItem>>
{
    public async Task<PagedResult<ProductCategoryItem>> Handle(ListProductCategoriesQuery q, CancellationToken ct)
    {
        ProductCategoryAccess.RequireAdmin(actor); _ = new Pagination(q.Page, q.PageSize).Offset;
        if (q.Search?.Length > 200 || q.ParentId == Guid.Empty || q.RootsOnly && q.ParentId is not null)
            throw new RequestFailure(400, "PRODUCT_CATEGORY_INVALID");
        var result = await repository.ListAsync(q.Search, q.Active, q.ParentId, q.RootsOnly, q.Page, q.PageSize, ct);
        return new(result.Items.Select(ProductCategoryItem.From).ToArray(), result.Page, result.PageSize, result.TotalCount);
    }
}
