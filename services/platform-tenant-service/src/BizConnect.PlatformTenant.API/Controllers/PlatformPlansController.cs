

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/platform/plans")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
public sealed class PlatformPlansController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlatformPlanListItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<PlatformPlanListItemResponse>>> Get(CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.PlatformCatalog.Queries.GetAvailablePlans.GetAvailablePlansQuery(), cancellationToken));
    [HttpGet("{planId:guid}")]
    [ProducesResponseType<PlatformPlanDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlatformPlanDetailResponse>> GetById(Guid planId, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.PlatformCatalog.Queries.GetAvailablePlan.GetAvailablePlanQuery(planId), cancellationToken));
}
