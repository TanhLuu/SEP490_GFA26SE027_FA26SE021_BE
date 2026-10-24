using MediatR;
using BizConnect.CommunityEvent.Application.Events.Commands.CreateEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.UpdateEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.PublishEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.OpenEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.CloseEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.CancelEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.CompleteEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.RegisterForEvent;
using BizConnect.CommunityEvent.Application.Events.Commands.CancelEventRegistration;
using BizConnect.CommunityEvent.Application.Events.Queries.GetEvent;
using BizConnect.CommunityEvent.Application.Events.Queries.GetEvents;
using BizConnect.CommunityEvent.Application.Events.Queries.GetAvailableEvents;
using BizConnect.CommunityEvent.Application.Events.Queries.GetMyEventRegistration;
using BizConnect.CommunityEvent.Application.Events.Queries.GetEventRegistrations;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/events")]
public sealed class EventsController(ISender sender, BizConnect.CommunityEvent.API.Integration.CommunityParticipantNames names) : ControllerBase
{
    [HttpGet("quota-usage")]
    public Task<EventQuotaUsage> QuotaUsage(Guid tenantId, CancellationToken ct) => sender.Send(new GetEventQuotaUsageQuery(tenantId), ct);
    [HttpPost]
    [ProducesResponseType(typeof(EventDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<EventDto>> Create(Guid tenantId, EventConfiguration request, CancellationToken ct)
    {
        var result = await sender.Send(new CreateEventCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(Get), new { tenantId, eventId = result.EventId }, result);
    }
    [HttpGet]
    public Task<PageResult<EventSummary>> List(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20, string? status = null) =>
        sender.Send(new GetEventsQuery(tenantId, new(page, pageSize), status), ct);
    [HttpGet("{eventId:guid}")]
    public Task<EventDto> Get(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new GetEventQuery(tenantId, eventId), ct);
    [HttpPut("{eventId:guid}")]
    public Task<EventDto> Update(Guid tenantId, Guid eventId, EventUpdateRequest request, CancellationToken ct) => sender.Send(new UpdateEventCommand(tenantId, eventId, request), ct);
    [HttpPost("{eventId:guid}/publish")]
    public Task<EventDto> Publish(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new PublishEventCommand(tenantId, eventId, request), ct);
    [HttpPost("{eventId:guid}/open")]
    public Task<EventDto> Open(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new OpenEventCommand(tenantId, eventId, request), ct);
    [HttpPost("{eventId:guid}/close")]
    public Task<EventDto> Close(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new CloseEventCommand(tenantId, eventId, request), ct);
    [HttpPost("{eventId:guid}/cancel")]
    public Task<EventDto> Cancel(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new CancelEventCommand(tenantId, eventId, request), ct);
    [HttpPost("{eventId:guid}/complete")]
    public Task<EventDto> Complete(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new CompleteEventCommand(tenantId, eventId, request), ct);
    [HttpGet("available")]
    public Task<PageResult<EventSummary>> Available(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20, string? view = null) => sender.Send(new GetAvailableEventsQuery(tenantId, new(page, pageSize), view), ct);
    [HttpPost("{eventId:guid}/registrations")]
    public Task<EventRegistrationDto> Register(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new RegisterForEventCommand(tenantId, eventId), ct);
    [HttpGet("{eventId:guid}/registrations/me")]
    public Task<EventRegistrationDto> Mine(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new GetMyEventRegistrationQuery(tenantId, eventId), ct);
    [HttpPost("{eventId:guid}/registrations/me/cancel")]
    public Task<EventRegistrationDto> CancelMine(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new CancelEventRegistrationCommand(tenantId, eventId, request), ct);
    [HttpGet("{eventId:guid}/registrations")]
    public async Task<PageResult<EventRegistrationDto>> Registrations(Guid tenantId, Guid eventId, CancellationToken ct, int page = 1, int pageSize = 20, string? status = null)
    {
        var result = await sender.Send(new GetEventRegistrationsQuery(tenantId, eventId, new(page, pageSize), status), ct);
        var directory = await names.ReadAsync(tenantId, [], result.Items.Select(r => r.CompanyId).Distinct().ToArray(), ct);
        return result with { Items = result.Items.Select(r => r with {
            CompanyName = directory.FirstOrDefault(n => n.CompanyId == r.CompanyId)?.CompanyName,
            AccountName = directory.FirstOrDefault(n => n.AccountId == r.AccountId)?.AccountName }).ToArray() };
    }
}
