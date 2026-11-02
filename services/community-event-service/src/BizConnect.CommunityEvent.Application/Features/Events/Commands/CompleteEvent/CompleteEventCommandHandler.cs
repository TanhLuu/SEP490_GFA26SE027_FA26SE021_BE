using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CompleteEvent;
public sealed class CompleteEventCommandHandler(IEventStore repository, IEventRegistrationStore registrationStore, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, ISender sender, IOutboxStore outbox) : IRequestHandler<CompleteEventCommand, EventDto>
{
    public async Task<EventDto> Handle(CompleteEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        EventAccessRules.Manage(authorizer, tenant);
        var e = await WithEventLockAsync(tenant, id, async e =>
        {
            EventRules.CheckVersion(e, request.Version);
            if ((await registrationStore.LifecycleRegistrationsAsync(id, ct)).Any(r => r.Status == EventRegistrationStatus.PENDING_PAYMENT))
                throw new BizConnect.CommunityEvent.Domain.Exceptions.EventStateException("Resolve pending event payments before completion.");
            EventRules.Transition(e, "complete", clock.GetUtcNow());
            repository.MarkEventChanged(e);
            return e;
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
