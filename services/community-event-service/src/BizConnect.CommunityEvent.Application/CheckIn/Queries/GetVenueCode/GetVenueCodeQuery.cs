using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Queries.GetVenueCode;

/// <summary>Staff (EVENT_CHECKIN) display the current venue code; the screen re-reads it every window.</summary>
public sealed record GetVenueCodeQuery(Guid Tenant, Guid EventId) : IRequest<VenueCodeDto>;

public sealed class GetVenueCodeQueryHandler(
    IEventRepository events,
    CheckInAccess access,
    IVenueCodeKey key,
    TimeProvider clock) : IRequestHandler<GetVenueCodeQuery, VenueCodeDto>
{
    public async Task<VenueCodeDto> Handle(GetVenueCodeQuery message, CancellationToken ct)
    {
        access.Staff(message.Tenant);
        var secret = key.Key ?? throw new EventStateException("Venue check-in is not configured.");
        var e = await events.FindAsync(message.Tenant, message.EventId, ct) ?? throw new NotFoundException();
        var now = clock.GetUtcNow();
        if (e.Status is not (EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED) || now > e.EndsAt) throw new EventStateException("Check-in is unavailable.");
        return VenueCodes.Issue(secret, message.Tenant, message.EventId, now);
    }
}
