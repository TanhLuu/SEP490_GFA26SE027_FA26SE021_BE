using BizConnect.CommunityEvent.Application.EventPlanning;
using BizConnect.CommunityEvent.Application.EventPlanning.Commands.RequestEventPlanProposal;
using BizConnect.CommunityEvent.Application.EventPlanning.Commands.ConfirmEventPlanProposal;
using BizConnect.CommunityEvent.Application.Events;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/event-planning")]
public sealed class EventPlanningController(ISender sender) : ControllerBase
{
    [HttpPost("proposals")]
    public Task<EventPlanProposal> Propose(Guid tenantId, EventPlanningRequest request, CancellationToken ct) =>
        sender.Send(new RequestEventPlanProposalCommand(tenantId, request), ct);

    [HttpPost("confirm")]
    [ProducesResponseType(typeof(EventDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<EventDto>> Confirm(Guid tenantId, ConfirmEventPlanProposalRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new ConfirmEventPlanProposalCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(EventsController.Get), "Events", new { tenantId, eventId = result.EventId }, result);
    }
}
