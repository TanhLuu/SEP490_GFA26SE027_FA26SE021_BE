using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

public sealed record SavedPostInput(Guid BusinessNeedId);
[ApiController, Authorize, Route("api/companies/{companyId:guid}/b2b/saved-posts")]
public sealed class SavedPostsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<SavedPostView>> Get(Guid companyId, CancellationToken ct, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        sender.Send(new GetSavedPostsQuery(companyId, page, pageSize, tenantId), ct);
    [HttpPost]
    public async Task<ActionResult<SavedPostView>> Save(Guid companyId, SavedPostInput input, CancellationToken ct) =>
        StatusCode(201, await sender.Send(new SavePostCommand(companyId, input.BusinessNeedId), ct));
    [HttpDelete("{savedPostId:guid}")]
    public async Task<IActionResult> Remove(Guid companyId, Guid savedPostId, CancellationToken ct)
    {
        await sender.Send(new RemoveSavedPostCommand(companyId, savedPostId), ct); return NoContent();
    }
}
