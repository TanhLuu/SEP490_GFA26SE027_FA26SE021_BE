using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Events.Queries.GetEvent;

public sealed record GetEventQuery(Guid Tenant, Guid Id) : IRequest<EventDto>;

public sealed class GetEventQueryHandler(
    IEventRepository repository,
    EventAccess access) : IRequestHandler<GetEventQuery, EventDto>
{
    public async Task<EventDto> Handle(GetEventQuery message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        if (access.CanReadManagement(tenant)) return EventDto.From(await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException());
        var context = await access.ResolveAsync(tenant, ct);
        var e = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        if (e.Status == EventStatus.DRAFT) throw new NotFoundException();
        EventAccess.EnsureEligible(e, context);
        return EventDto.From(e);
    }
}
