using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.UpdateEvent;
public sealed class UpdateEventCommandHandler(IEventStore repository, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, ISender sender, IOutboxStore outbox) : IRequestHandler<UpdateEventCommand, EventDto>
{
    public async Task<EventDto> Handle(UpdateEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        EventRules.Manage(authorizer, tenant);
        var e = await WithEventLockAsync(tenant, id, e =>
        {
            e.CheckVersion(request.Version);
            e.Update(request.Configuration, clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return Task.FromResult(e);
        }, ct);
        return EventDto.From(e);
    }

    private Task<T> WithEventLockAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct) => mutations.InEventLockAsync(tenant, id, async entity =>
    {
        var e = entity ?? throw new BizConnect.CommunityEvent.Application.Common.NotFoundException();
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        var result = await action(e);
        foreach (var r in mutations.ChangedRegistrations(e.EventId))
            outbox.Append(CommunityLifecycleMessages.Registration(e, r, clock.GetUtcNow()));
        await mutations.FlushAsync(ct);
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        return result;
    }, ct);
}
