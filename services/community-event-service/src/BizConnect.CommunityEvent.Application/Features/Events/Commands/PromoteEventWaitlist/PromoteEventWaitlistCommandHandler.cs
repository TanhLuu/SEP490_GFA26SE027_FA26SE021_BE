using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
public sealed class PromoteEventWaitlistCommandHandler(IEventRegistrationStore registrationStore, IEventMutationStore mutations, IOutboxStore outbox, TimeProvider clock, ICommunityPackagePolicy tenants, IEventBillingClient billing) : IRequestHandler<PromoteEventWaitlistCommand, bool>
{
    public async Task<bool> Handle(PromoteEventWaitlistCommand command, CancellationToken ct)
    {
        var e = command.Event;
        var now = clock.GetUtcNow();
        if (e.Status != EventStatus.OPEN || now >= e.StartsAt || e.RegistrationClosesAt <= now || e.RegistrationOpensAt > now)
            return false;
        var occupied = await registrationStore.OccupiedAsync(e.EventId, ct);
        var available = e.Capacity is { } capacity ? Math.Max(0, capacity - occupied) : 100;
        if (available == 0)
            return false;
        var waiting = await registrationStore.WaitingAsync(e.EventId, (int)Math.Min(available, 100), ct);
        // Members of a suspended association can neither pay nor open the event, and a fee cannot be paid
        // without a payout account in use: the seat waits until that is restored.
        if (waiting.Count > 0 && !await CanTakeSeatsAsync(e, ct))
            return false;
        foreach (var r in waiting)
        {
            EventRegistrationRules.Promote(r, e, occupied++, now);
            if (r.Status == EventRegistrationStatus.PENDING_PAYMENT)
                outbox.Append(EventFeeMessages.Request(e, r));
        }

        foreach (var r in mutations.ChangedRegistrations(e.EventId))
            outbox.Append(CommunityLifecycleMessages.Registration(e, r, clock.GetUtcNow()));
        if (waiting.Count > 0)
            await mutations.FlushAsync(ct);
        return waiting.Count > 0;
    }

    private async Task<bool> CanTakeSeatsAsync(Event e, CancellationToken ct)
    {
        try
        {
            return await tenants.TenantStatusAsync(e.TenantId, ct) == "ACTIVE" && (!e.PaymentRequired || await billing.CanReceiveAsync(e.TenantId, ct));
        }
        catch (ExternalDependencyUnavailableException)
        {
            // The lifecycle sweep promotes them once both are known again.
            return false;
        }
    }
}
