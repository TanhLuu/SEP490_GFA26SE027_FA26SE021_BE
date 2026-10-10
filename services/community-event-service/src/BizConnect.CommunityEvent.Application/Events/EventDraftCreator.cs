using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Events;

public sealed class EventDraftCreator(IEventRepository repository, EventAccess access, ICurrentActor actor)
{
    public async Task<EventDto> CreateAsync(Guid tenant, EventConfiguration request, CancellationToken ct)
    {
        access.Manage(tenant);
        ct.ThrowIfCancellationRequested();
        var e = await repository.CreateDraftAsync(tenant,
            now => Event.Create(tenant, actor.AccountId!.Value, request, now), ct);
        return EventDto.From(e);
    }
}
