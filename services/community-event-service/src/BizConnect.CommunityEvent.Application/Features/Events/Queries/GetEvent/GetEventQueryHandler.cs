using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Queries.GetEvent;
public sealed class GetEventQueryHandler(ISender sender, IEventStore repository, ICommunityAccessAuthorizer authorizer) : IRequestHandler<GetEventQuery, EventDto>
{
    public async Task<EventDto> Handle(GetEventQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        if (EventRules.CanReadManagement(authorizer, tenant))
            return EventDto.From(await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException());
        var context = await sender.Send(new ResolveEventParticipantQuery(tenant), ct);
        var e = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        if (e.Status == EventStatus.DRAFT)
            throw new NotFoundException();
        EventRules.EnsureEligible(e, context);
        return EventDto.From(e);
    }
}
