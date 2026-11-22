using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetRecommendedPosts;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

[ApiController, Authorize]
[Route("api/companies/{companyId:guid}/b2b/recommended-posts")]
public sealed class RecommendedPostsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<RecommendedPostView>> List(Guid companyId, [FromQuery] Guid tenantId,
        CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] Guid? productCategoryId = null) =>
        sender.Send(new GetRecommendedPostsQuery(companyId, tenantId, page, pageSize, productCategoryId), ct);
}
