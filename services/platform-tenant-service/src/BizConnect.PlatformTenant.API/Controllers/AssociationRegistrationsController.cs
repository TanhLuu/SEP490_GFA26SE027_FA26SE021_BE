using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController]
[Route("api/association-registrations")]
[Authorize(Policy = AuthorizationPolicies.Authenticated)]
public sealed class AssociationRegistrationsController(IMediator mediator) : ControllerBase
{
    [HttpPost("{id:guid}/select-plan")]
    public async Task<ActionResult<object>> SelectInitialPlan(Guid id, BizConnect.PlatformTenant.Application.Features.AdminTenants.SelectInitialPlanRequest request, CancellationToken ct) => Ok(new { subscriptionId = await mediator.Send(new BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.SelectInitialPlan.SelectInitialPlanCommand(id, request.PlanVersionId), ct) });
    [HttpGet("{id:guid}")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssociationRegistrationResponse>> GetById(Guid id, CancellationToken cancellationToken) => Ok(await mediator.Send(new CQRS.AssociationRegistrations.Queries.GetById.GetByIdQuery(id), cancellationToken));
}
