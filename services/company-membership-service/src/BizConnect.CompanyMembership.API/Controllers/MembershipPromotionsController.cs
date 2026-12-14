using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.DeletePromotion;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.EndPromotion;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.SavePromotion;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Queries.ListPromotions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
namespace BizConnect.CompanyMembership.API.Controllers;
/// <summary>Package promotions managed by the association administrator.</summary>
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-promotions"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipPromotionsController(IMediator mediator) : ControllerBase
{
    /// <summary>One page of promotions, newest start first; status CURRENT (not ended yet) or ENDED, search by name.</summary>
    [HttpGet]
    public Task<MembershipPage<PromotionView>> List(Guid tenantId, CancellationToken ct, [FromQuery] Guid? packageId = null, [FromQuery] string? status = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListPromotionsQuery(tenantId, packageId, status, search, page, pageSize), ct);
    [HttpPost]
    public async Task<ActionResult<PromotionView>> Create(Guid tenantId, PromotionInput input, CancellationToken ct) => StatusCode(201, await mediator.Send(new SavePromotionCommand(tenantId, null, input), ct));
    [HttpPut("{promotionId:guid}")]
    public Task<PromotionView> Update(Guid tenantId, Guid promotionId, PromotionInput input, CancellationToken ct) => mediator.Send(new SavePromotionCommand(tenantId, promotionId, input), ct);
    [HttpPost("{promotionId:guid}/end")]
    public Task<PromotionView> End(Guid tenantId, Guid promotionId, CancellationToken ct) => mediator.Send(new EndPromotionCommand(tenantId, promotionId), ct);
    [HttpDelete("{promotionId:guid}")]
    public async Task<IActionResult> Delete(Guid tenantId, Guid promotionId, CancellationToken ct)
    {
        await mediator.Send(new DeletePromotionCommand(tenantId, promotionId), ct);
        return NoContent();
    }
}
