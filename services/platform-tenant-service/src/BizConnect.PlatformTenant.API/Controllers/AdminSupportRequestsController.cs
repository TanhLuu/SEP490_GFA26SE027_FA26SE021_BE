using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/support-requests")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminSupportRequestsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupportRequestResponse>>> GetAll(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Queries.GetAll.GetAllQuery(), cancellationToken));

    [HttpGet("{requestId:guid}")]
    public async Task<ActionResult<SupportRequestResponse>> GetById(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Queries.GetById.GetByIdQuery(requestId), cancellationToken));

    [HttpPost("{requestId:guid}/start")]
    public async Task<ActionResult<SupportRequestResponse>> Start(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Commands.Start.StartCommand(requestId), cancellationToken));

    [HttpPost("{requestId:guid}/resolve")]
    public async Task<ActionResult<SupportRequestResponse>> Resolve(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Commands.Resolve.ResolveCommand(requestId), cancellationToken));

    [HttpPost("{requestId:guid}/close")]
    public async Task<ActionResult<SupportRequestResponse>> Close(Guid requestId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Commands.Close.CloseCommand(requestId), cancellationToken));

    [HttpPost("{requestId:guid}/access-grants")]
    [ProducesResponseType(typeof(SupportAccessGrantResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<SupportAccessGrantResponse>> GrantAccess(Guid requestId, CreateSupportAccessGrantRequest request, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new CQRS.AdminSupportRequests.Commands.GrantAccess.GrantAccessCommand(requestId, request), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { requestId }, response);
    }

    [HttpPost("{requestId:guid}/access-grants/{grantId:guid}/revoke")]
    public async Task<ActionResult<SupportAccessGrantResponse>> RevokeAccess(Guid requestId, Guid grantId, CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminSupportRequests.Commands.RevokeAccess.RevokeAccessCommand(requestId, grantId), cancellationToken));
}
