using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.SaveProductCategory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Commands.DeleteProductCategory;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.ListProductCategories;
using BizConnect.B2BNetworking.Application.Features.ProductCategories.Queries.GetProductCategoryTree;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;
[ApiController, Authorize, Route("api/admin/product-categories")]
public sealed class ProductCategoriesAdminController(ISender mediator) : ControllerBase
{
    [HttpGet] public Task<PagedResult<ProductCategoryItem>> List(CancellationToken ct, string? search = null, bool? active = null,
        Guid? parentId = null, bool rootsOnly = false, int page = 1, int pageSize = 20) =>
        mediator.Send(new ListProductCategoriesQuery(search, active, parentId, rootsOnly, page, pageSize), ct);
    [HttpPost] public async Task<ActionResult<ProductCategoryItem>> Create(ProductCategoryInput input, CancellationToken ct) =>
        StatusCode(201, await mediator.Send(new SaveProductCategoryCommand(null, input), ct));
    [HttpPut("{id:guid}")] public Task<ProductCategoryItem> Update(Guid id, ProductCategoryInput input, CancellationToken ct) =>
        mediator.Send(new SaveProductCategoryCommand(id, input), ct);
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, [FromQuery] long? expectedVersion, CancellationToken ct)
    { await mediator.Send(new DeleteProductCategoryCommand(id, expectedVersion), ct); return NoContent(); }
}
[ApiController, Authorize, Route("api/product-categories")]
public sealed class ProductCategoriesController(ISender mediator) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<ProductCategoryNode>> Tree(CancellationToken ct) => mediator.Send(new GetProductCategoryTreeQuery(), ct);
}
