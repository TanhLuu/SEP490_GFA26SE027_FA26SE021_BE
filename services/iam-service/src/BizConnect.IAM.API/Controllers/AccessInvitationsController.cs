using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Invitations;
using BizConnect.IAM.Application.Features.Invitations.Commands.AcceptInvitation;
using BizConnect.IAM.Application.Features.Invitations.Commands.CancelInvitation;
using BizConnect.IAM.Application.Features.Invitations.Commands.CreateInvitation;
using BizConnect.IAM.Application.Features.Invitations.Commands.RegisterInvitation;
using BizConnect.IAM.Application.Features.Invitations.Commands.ResendInvitation;
using BizConnect.IAM.Application.Features.Invitations.Queries.GetInvitation;
using BizConnect.IAM.Application.Features.Invitations.Queries.InspectInvitation;
using BizConnect.IAM.Application.Features.Invitations.Queries.ListInvitations;
using BizConnect.IAM.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace BizConnect.IAM.API.Controllers;

[ApiController, Authorize, Route("api/access-invitations"), RequestSizeLimit(16_384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccessInvitationsController(IMediator mediator) : ControllerBase
{
    [HttpPost, ProducesResponseType(typeof(InvitationView), StatusCodes.Status201Created)]
    public async Task<ActionResult<InvitationView>> Create(CreateInvitationRequest request, CancellationToken ct)
    { var invitation = await mediator.Send(new CreateInvitationCommand(request), ct); return CreatedAtAction(nameof(Get), new { id = invitation.InvitationId }, invitation); }
    [HttpGet]
    public Task<Page<InvitationView>> List([FromQuery, BindRequired] ScopeType targetScopeType, [FromQuery, BindRequired] Guid targetScopeId,
        CancellationToken ct, AccessInvitationStatus? status = null, string? inviteeEmail = null, int page = 1, int pageSize = 20)
        => mediator.Send(new ListInvitationsQuery(targetScopeType, targetScopeId, status, inviteeEmail, page, pageSize), ct);
    [HttpGet("{id:guid}")]
    public Task<InvitationView> Get(Guid id, CancellationToken ct) => mediator.Send(new GetInvitationQuery(id), ct);
    [HttpPost("{id:guid}/cancel")]
    public Task<InvitationView> Cancel(Guid id, VersionRequest request, CancellationToken ct) => mediator.Send(new CancelInvitationCommand(id, request), ct);
    [HttpPost("{id:guid}/resend"), ProducesResponseType(typeof(InvitationView), StatusCodes.Status201Created)]
    public async Task<ActionResult<InvitationView>> Resend(Guid id, VersionRequest request, CancellationToken ct)
    { var invitation = await mediator.Send(new ResendInvitationCommand(id, request), ct); return CreatedAtAction(nameof(Get), new { id = invitation.InvitationId }, invitation); }
    [HttpPost("inspect"), AllowAnonymous, EnableRateLimiting("iam-invitations")]
    public Task<InvitationInspection> Inspect(InvitationTokenRequest request, CancellationToken ct) => mediator.Send(new InspectInvitationQuery(request), ct);
    [HttpPost("accept"), EnableRateLimiting("iam-invitations")]
    public Task<InvitationAcceptance> Accept(InvitationTokenRequest request, CancellationToken ct) => mediator.Send(new AcceptInvitationCommand(request), ct);
    [HttpPost("accept/register"), AllowAnonymous, EnableRateLimiting("iam-invitations"), ProducesResponseType(typeof(InvitationAcceptance), StatusCodes.Status201Created)]
    public async Task<ActionResult<InvitationAcceptance>> Register(RegisterInvitationRequest request, CancellationToken ct)
        => StatusCode(201, await mediator.Send(new RegisterInvitationCommand(request), ct));
}
