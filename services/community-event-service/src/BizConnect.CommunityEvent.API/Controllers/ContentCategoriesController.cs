using MediatR;
using BizConnect.CommunityEvent.Application.Content.Commands.CreateContentCategory;
using BizConnect.CommunityEvent.Application.Content.Commands.UpdateContentCategory;
using BizConnect.CommunityEvent.Application.Content.Commands.DeactivateContentCategory;
using BizConnect.CommunityEvent.Application.Content.Queries.GetContentCategories;
using BizConnect.CommunityEvent.Application.Content.Queries.GetContentCategory;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/content/categories")]
public sealed class ContentCategoriesController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CategoryResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<CategoryResponse>> Create(Guid tenantId, CategoryWriteRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateContentCategoryCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(Get), new { tenantId, categoryId = result.CategoryId }, result);
    }

    [HttpGet]
    public Task<PageResult<CategoryResponse>> List(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20) =>
        sender.Send(new GetContentCategoriesQuery(tenantId, new PageRequest(page, pageSize)), ct);

    [HttpGet("{categoryId:guid}")]
    public Task<CategoryResponse> Get(Guid tenantId, Guid categoryId, CancellationToken ct) =>
        sender.Send(new GetContentCategoryQuery(tenantId, categoryId), ct);

    [HttpPut("{categoryId:guid}")]
    public Task<CategoryResponse> Update(Guid tenantId, Guid categoryId, CategoryWriteRequest request, CancellationToken ct) =>
        sender.Send(new UpdateContentCategoryCommand(tenantId, categoryId, request), ct);

    [HttpPost("{categoryId:guid}/deactivate")]
    public Task<CategoryResponse> Deactivate(Guid tenantId, Guid categoryId, CancellationToken ct) =>
        sender.Send(new DeactivateContentCategoryCommand(tenantId, categoryId), ct);
}
