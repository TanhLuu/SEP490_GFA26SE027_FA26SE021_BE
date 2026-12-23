using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.PublishEvent;
public sealed class PublishEventCommandHandler(IEventStore repository, IOutboxStore outbox, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, ISender sender, IEventBillingClient billing) : IRequestHandler<PublishEventCommand, EventDto>
{
    public async Task<EventDto> Handle(PublishEventCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var id = message.Id;
        var request = message.Request;
        EventAccessRules.Manage(authorizer, tenant);
        var draft = await repository.FindAsync(tenant, id, ct) ?? throw new NotFoundException();
        EventRules.CheckVersion(draft, request.Version);
        if (draft.Status != EventStatus.DRAFT)
            throw new EventStateException();
        // A fee nobody can pay must not be announced. The draft itself may be saved without an account.
        var receivable = !draft.PaymentRequired || await billing.CanReceiveAsync(tenant, ct);
        var e = await WithEventLockAsync(tenant, id, e =>
        {
            EventRules.CheckVersion(e, request.Version);
            var now = clock.GetUtcNow();
            EventRules.Transition(e, "publish", now);
            if (e.PaymentRequired && !receivable)
                throw new EventStateException("The association has no payout account in use.", "PAYOUT_ACCOUNT_REQUIRED");
            repository.MarkEventChanged(e);
            // Committed with the transition; member Business Owners are notified after commit.
            outbox.Append(EventAnnouncements.PublishedMessage(e, now));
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
