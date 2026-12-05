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
        if (EventAccessRules.CanReadManagement(authorizer, tenant))
            return await DetailAsync(await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException(), ct);
        var context = await sender.Send(new ResolveEventParticipantQuery(tenant), ct);
        var e = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        if (e.Status == EventStatus.DRAFT)
            throw new NotFoundException();
        EventAccessRules.EnsureEligible(e, context);
        return await DetailAsync(e, ct);
    }

    private async Task<EventDto> DetailAsync(Event e, CancellationToken ct) =>
        EventDto.From(e, await repository.RegistrationCountsAsync(e.TenantId, e.EventId, ct));
}
