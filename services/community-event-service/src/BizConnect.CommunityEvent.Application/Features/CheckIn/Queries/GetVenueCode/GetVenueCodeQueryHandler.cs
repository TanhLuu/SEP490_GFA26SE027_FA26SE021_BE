using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Rules;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetVenueCode;
public sealed class GetVenueCodeQueryHandler(IEventStore events, IVenueCodeKey key, TimeProvider clock, ICommunityAccessAuthorizer authorizer) : IRequestHandler<GetVenueCodeQuery, VenueCodeDto>
{
    public async Task<VenueCodeDto> Handle(GetVenueCodeQuery message, CancellationToken ct)
    {
        CheckInRules.Staff(authorizer, message.Tenant);
        var secret = key.Key ?? throw new EventStateException("Venue check-in is not configured.");
        var e = await events.FindAsync(message.Tenant, message.EventId, ct) ?? throw new NotFoundException();
        var now = clock.GetUtcNow();
        if (e.Status is not (EventStatus.PUBLISHED or EventStatus.OPEN or EventStatus.CLOSED) || !CheckInPolicy.InWindow(e, now))
            throw new EventStateException("Check-in is unavailable.");
        var venue = VenueCodes.Issue(secret, message.Tenant, message.EventId, now);
        return venue.ExpiresAt <= e.EndsAt ? venue : venue with
        {
            ExpiresAt = e.EndsAt,
            RefreshAfterSeconds = (int)Math.Ceiling((e.EndsAt - now).TotalSeconds)
        };
    }
}
