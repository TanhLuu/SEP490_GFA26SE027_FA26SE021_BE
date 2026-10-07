using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Events;

public sealed class EventDraftCreator(IEventRepository repository, EventAccess access, ICurrentActor actor, TimeProvider clock)
{
    public async Task<EventDto> CreateAsync(Guid tenant, EventConfiguration request, CancellationToken ct)
    {
        access.Manage(tenant);
        ct.ThrowIfCancellationRequested();
        var e = Event.Create(tenant, actor.AccountId!.Value, request, clock.GetUtcNow());
        await repository.CreateAsync(e, ct);
        return EventDto.From(e);
    }
}
