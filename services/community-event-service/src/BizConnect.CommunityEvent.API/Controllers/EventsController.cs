using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventQuotaUsage;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CreateEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.UpdateEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PublishEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CloseEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RegisterForEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEventRegistration;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvent;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvents;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetAvailableEvents;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetMyEventRegistration;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventRegistrations;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventFeeRefunds;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEventFeeRefundHistory;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RecordEventFeeRefund;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.RevokeEventFeeRefund;
using BizConnect.CommunityEvent.API.Security;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.ConfirmEventHeld;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/events")]
public sealed class EventsController(ISender sender) : ControllerBase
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
    public Task<PageResult<EventSummary>> List(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20, string? status = null, bool upcoming = false) => sender.Send(new GetEventsQuery(tenantId, new(page, pageSize), status, upcoming), ct);
    [HttpGet("{eventId:guid}"), AllowOwnRegistrationRead]
    public Task<EventDto> Get(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new GetEventQuery(tenantId, eventId), ct);
    [HttpPut("{eventId:guid}")]
    public Task<EventDto> Update(Guid tenantId, Guid eventId, EventUpdateRequest request, CancellationToken ct) => sender.Send(new UpdateEventCommand(tenantId, eventId, request), ct);
    [HttpPost("{eventId:guid}/publish")]
    public Task<EventDto> Publish(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new PublishEventCommand(tenantId, eventId, request), ct);
    [HttpPost("{eventId:guid}/close")]
    public Task<EventDto> Close(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new CloseEventCommand(tenantId, eventId, request), ct);
    [HttpPost("{eventId:guid}/cancel"), AllowWhileSuspended]
    public Task<EventDto> Cancel(Guid tenantId, Guid eventId, EventCancelRequest request, CancellationToken ct) => sender.Send(new CancelEventCommand(tenantId, eventId, request), ct);
    /// <summary>Association Admin: a paid event that ended while the association was suspended did take place.</summary>
    [HttpPost("{eventId:guid}/confirm-held"), AllowWhileSuspended]
    public Task<EventDto> ConfirmHeld(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new ConfirmEventHeldCommand(tenantId, eventId, request), ct);
    [HttpGet("available")]
    public Task<PageResult<EventSummary>> Available(Guid tenantId, CancellationToken ct, int page = 1, int pageSize = 20, string? view = null) => sender.Send(new GetAvailableEventsQuery(tenantId, new(page, pageSize), view), ct);
    [HttpPost("{eventId:guid}/registrations")]
    public Task<EventRegistrationDto> Register(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new RegisterForEventCommand(tenantId, eventId), ct);
    [HttpGet("{eventId:guid}/registrations/me"), AllowOwnRegistrationRead]
    public Task<EventRegistrationDto> Mine(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new GetMyEventRegistrationQuery(tenantId, eventId), ct);
    [HttpPost("{eventId:guid}/registrations/me/cancel")]
    public Task<EventRegistrationDto> CancelMine(Guid tenantId, Guid eventId, EventVersionRequest request, CancellationToken ct) => sender.Send(new CancelEventRegistrationCommand(tenantId, eventId, request), ct);
    [HttpGet("{eventId:guid}/registrations")]
    public async Task<PageResult<EventRegistrationDto>> Registrations(Guid tenantId, Guid eventId, CancellationToken ct, int page = 1, int pageSize = 20, string? status = null)
    {
        return await sender.Send(new GetEventRegistrationsQuery(tenantId, eventId, new(page, pageSize), status), ct);
    }

    /// <summary>Collected fees of this cancelled paid event and the refunds the association recorded.</summary>
    [HttpGet("{eventId:guid}/fee-refunds")]
    public Task<PageResult<EventRegistrationDto>> FeeRefunds(Guid tenantId, Guid eventId, CancellationToken ct, int page = 1, int pageSize = 20) => sender.Send(new GetEventFeeRefundsQuery(tenantId, eventId, new(page, pageSize)), ct);

    /// <summary>Every refund statement of one registration, withdrawn ones with their reason.</summary>
    [HttpGet("{eventId:guid}/registrations/{registrationId:guid}/refund-history")]
    public Task<IReadOnlyList<EventFeeRefundHistoryEntry>> RefundHistory(Guid tenantId, Guid eventId, Guid registrationId, CancellationToken ct) => sender.Send(new GetEventFeeRefundHistoryQuery(tenantId, eventId, registrationId), ct);

    /// <summary>Association Admin: the fee of this cancelled event was paid back outside BizConnect.</summary>
    [HttpPost("{eventId:guid}/registrations/{registrationId:guid}/refund"), AllowWhileSuspended]
    public Task<EventFeePayment> RecordRefund(Guid tenantId, Guid eventId, Guid registrationId, EventFeeRefundRequest request, CancellationToken ct) => sender.Send(new RecordEventFeeRefundCommand(tenantId, eventId, registrationId, request), ct);
    [HttpPost("{eventId:guid}/registrations/{registrationId:guid}/refund/revoke"), AllowWhileSuspended]
    public Task<EventFeePayment> RevokeRefund(Guid tenantId, Guid eventId, Guid registrationId, EventFeeRefundRevokeRequest request, CancellationToken ct) => sender.Send(new RevokeEventFeeRefundCommand(tenantId, eventId, registrationId, request), ct);
}
