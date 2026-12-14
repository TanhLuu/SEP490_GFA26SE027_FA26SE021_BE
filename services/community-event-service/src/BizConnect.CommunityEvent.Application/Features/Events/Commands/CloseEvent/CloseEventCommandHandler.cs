using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CloseEvent;
public sealed class CloseEventCommandHandler(IEventStore repository, IEventRegistrationStore registrationStore, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, ISender sender, IOutboxStore outbox) : IRequestHandler<CloseEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CloseEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        EventAccessRules.Manage(authorizer, tenant);
        var waitlistClosed = new HashSet<Guid>();
        var e = await WithEventLockAsync(tenant, id, async e =>
        {
            EventRules.CheckVersion(e, request.Version);
            var now = clock.GetUtcNow();
            EventRules.Transition(e, "close", now);
            repository.MarkEventChanged(e);
            // No seat can free up once registration closes: waitlisted requests end with a notice.
            foreach (var r in (await registrationStore.LifecycleRegistrationsAsync(id, ct)).Where(r => r.Status == EventRegistrationStatus.WAITLISTED))
            {
                EventRegistrationRules.CloseWaitlist(r, now);
                waitlistClosed.Add(r.RegistrationId);
            }
            return e;
        }, ct, waitlistClosed);
        return EventDto.From(e);
    }

    private Task<T> WithEventLockAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct, HashSet<Guid> waitlistClosed) => mutations.InEventLockAsync(tenant, id, async entity =>
    {
        var e = entity ?? throw new BizConnect.CommunityEvent.Application.Common.NotFoundException();
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        var result = await action(e);
        foreach (var r in mutations.ChangedRegistrations(e.EventId))
            outbox.Append(CommunityLifecycleMessages.Registration(e, r, clock.GetUtcNow(), waitlistClosed.Contains(r.RegistrationId) ? CommunityLifecycleMessages.WaitlistClosed : null));
        await mutations.FlushAsync(ct);
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        return result;
    }, ct);
}
