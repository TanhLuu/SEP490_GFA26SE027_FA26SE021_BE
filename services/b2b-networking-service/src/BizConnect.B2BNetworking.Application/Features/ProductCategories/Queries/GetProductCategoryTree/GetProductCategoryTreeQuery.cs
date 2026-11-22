using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.GetProductCategoryTree;
public sealed record GetProductCategoryTreeQuery : IQuery<IReadOnlyList<ProductCategoryNode>>, IPackageExemptRequest;
