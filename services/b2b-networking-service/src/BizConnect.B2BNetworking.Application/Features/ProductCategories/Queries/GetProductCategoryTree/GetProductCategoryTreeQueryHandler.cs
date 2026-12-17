using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.GetProductCategoryTree;
public sealed class GetProductCategoryTreeQueryHandler(IProductCategoryStore repository, ICurrentActor actor)
    : IRequestHandler<GetProductCategoryTreeQuery, IReadOnlyList<ProductCategoryNode>>
{
    public async Task<IReadOnlyList<ProductCategoryNode>> Handle(GetProductCategoryTreeQuery q, CancellationToken ct)
    {
        if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        var items = await repository.ActiveTreeAsync(ct);
        var children = items.Where(x => x.ParentId.HasValue && x.IsActive).ToLookup(x => x.ParentId);
        return items.Where(x => x.ParentId is null && x.IsActive && children.Contains(x.ProductCategoryId)).OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ThenBy(x => x.Code)
            .Select(root => new ProductCategoryNode(root.ProductCategoryId, root.Code, root.Name, root.SortOrder,
                children[root.ProductCategoryId].OrderBy(x => x.Name).ThenBy(x => x.Code)
                    .Select(leaf => new ProductCategoryNode(leaf.ProductCategoryId, leaf.Code, leaf.Name, leaf.SortOrder, [])).ToArray())).ToArray();
    }
}
