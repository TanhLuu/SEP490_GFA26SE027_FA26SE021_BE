using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.UpdateEvent;
public sealed class UpdateEventCommandHandler(IEventStore repository, IEventRegistrationStore registrationStore, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, ISender sender, IOutboxStore outbox) : IRequestHandler<UpdateEventCommand, EventDto>
{
    public async Task<EventDto> Handle(UpdateEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        EventAccessRules.Manage(authorizer, tenant);
        var e = await WithEventLockAsync(tenant, id, async e =>
        {
            EventRules.CheckVersion(e, request.Version);
            var now = clock.GetUtcNow();
            var hadSchedule = e.RegistrationOpensAt is not null;
            var previousTime = (e.StartsAt, e.EndsAt);
            if (e.Status == EventStatus.DRAFT)
                EventRules.Update(e, request.Configuration, now);
            else if (EventRules.UpdatePublished(e, request.Configuration, await registrationStore.OccupiedAsync(id, ct), now))
            {
                // Only confirmed participants need a replacement link. Time changes affect everyone.
                var linkOnly = e.EventFormat == EventFormat.ONLINE && previousTime == (e.StartsAt, e.EndsAt);
                var accounts = (await registrationStore.LifecycleRegistrationsAsync(id, ct))
                    .Where(r => r.Status == EventRegistrationStatus.CONFIRMED ||
                        (!linkOnly && r.Status is EventRegistrationStatus.PENDING_PAYMENT or EventRegistrationStatus.WAITLISTED))
                    .Select(r => r.AccountId).Distinct().ToArray();
                if (accounts.Length > 0)
                    outbox.Append(CommunityLifecycleMessages.EventChanged(e, accounts, now, linkOnly));
            }

            if (hadSchedule && e.Status == EventStatus.PUBLISHED && e.RegistrationOpensAt is null && now < e.StartsAt &&
                (e.RegistrationClosesAt is null || now < e.RegistrationClosesAt))
            {
                EventRules.Transition(e, "open", now);
                outbox.Append(EventAnnouncements.RegistrationOpenedMessage(e, now));
            }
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
