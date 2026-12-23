using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using Microsoft.Extensions.Logging;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;

namespace BizConnect.CommunityEvent.Application.Features.Maintenance.Commands.AdvanceEventLifecycle;
public sealed class AdvanceEventLifecycleCommandHandler(IEventStore repository, IEventRegistrationStore registrations, IEventBillingClient billing, IEventMutationStore mutations, IOutboxStore outbox, ISender sender, TimeProvider clock, ICommunityPackagePolicy tenants) : IRequestHandler<AdvanceEventLifecycleCommand, bool>
{
    public Task<bool> Handle(AdvanceEventLifecycleCommand command, CancellationToken ct) => WithEventLockAsync(command.TenantId, command.EventId, async (e, waitlistClosed) =>
    {
        var now = command.Now;
        if (e.Status == EventStatus.CANCELLING)
        {
            var entries = await registrations.LifecycleRegistrationsAsync(e.EventId, ct);
            // The event lock also serializes invoice creation. Billing keeps paid invoices and accepts retries by event ID.
            Exception? refused = null;
            foreach (var batch in entries.Select(r => r.RegistrationId).Chunk(1000))
            {
                try
                {
                    await billing.CancelEventFeesAsync(e.TenantId, e.EventId, batch, ct);
                }
                catch (Exception error) when (error is EventPaymentConflictException or ExternalDependencyUnavailableException)
                {
                    // The other batches are closed now; the event itself waits until every batch is.
                    refused ??= error;
                }
            }
            if (refused is not null)
                throw refused;
            var completedAt = clock.GetUtcNow();
            EventRules.Transition(e, "finish-cancellation", completedAt);
            foreach (var registration in entries.Where(r => r.Status != EventRegistrationStatus.CANCELLED))
                EventRegistrationRules.Cancel(registration, e, completedAt);
            repository.MarkEventChanged(e);
            return true;
        }
        if (e.Status == EventStatus.CANCELLED)
            return false;

        // Registration opens by itself at the time the organizer scheduled.
        if (e.Status == EventStatus.PUBLISHED && e.RegistrationOpensAt <= now && now < e.StartsAt && (e.RegistrationClosesAt is null || now < e.RegistrationClosesAt))
        {
            EventRules.Transition(e, "open", now);
            outbox.Append(EventAnnouncements.RegistrationOpenedMessage(e, now));
            repository.MarkEventChanged(e);
        }

        // A published event that never opened registration closes when it starts, so it completes like any other.
        if (e.Status == EventStatus.PUBLISHED && now >= e.StartsAt)
        {
            EventRules.Transition(e, "close", now);
            repository.MarkEventChanged(e);
        }

        if (e.Status == EventStatus.OPEN && (now >= e.StartsAt || e.RegistrationClosesAt <= now))
        {
            EventRules.Transition(e, "close", now);
            repository.MarkEventChanged(e);
        }

        var lifecycle = await registrations.LifecycleRegistrationsAsync(e.EventId, ct);
        var unanswered = 0;
        // Another order every sweep: the same unanswered fees must not always come first and hide the ones behind them.
        foreach (var r in lifecycle.Where(r => r.Status == EventRegistrationStatus.PENDING_PAYMENT && (r.HoldExpiresAt ?? r.RegisteredAt.AddMinutes(15)) <= now).OrderBy(_ => Random.Shared.Next()))
        {
            try
            {
                if (r.BillingInvoiceId is not null)
                {
                    var invoice = await billing.InvoiceAsync(e.TenantId, r.RegistrationId, ct);
                    unanswered = 0;
                    if (invoice?.Status == "PAID")
                    {
                        EventRegistrationRules.ConfirmVerifiedPayment(r, e, invoice.InvoiceId, await registrations.OccupiedAsync(e.EventId, ct));
                        continue;
                    }
                }

                await billing.CancelUnpaidAsync(e.TenantId, r.RegistrationId, [r.RegistrationId], ct);
                EventRegistrationRules.CancelFailedPayment(r, now);
            }
            catch (EventPaymentConflictException)
            {
                // Money collected or provider still processing: keep the reserved seat.
                unanswered = 0;
            }
            catch (ExternalDependencyUnavailableException)
            {
                // Unknown for this company only: its seat stays, the others and the event itself go on.
                if (++unanswered == EventFeeSweep.MaxUnanswered)
                    break;
            }
        }

        // Once registration has closed no seat can free up for the waitlist: those requests end, with a notice.
        if (e.Status is EventStatus.CLOSED or EventStatus.COMPLETED)
            foreach (var r in lifecycle.Where(r => r.Status == EventRegistrationStatus.WAITLISTED))
            {
                EventRegistrationRules.CloseWaitlist(r, now);
                waitlistClosed.Add(r.RegistrationId);
            }

        // An event ends only here, by itself at its end time (organizers have no "complete" action): no payment may
        // still be pending (a hold the provider is still processing waits for the next run).
        if (e.Status == EventStatus.CLOSED && now >= e.EndsAt && lifecycle.All(r => r.Status != EventRegistrationStatus.PENDING_PAYMENT)
            && await CompletesItselfAsync(e, lifecycle, now, ct))
        {
            EventRules.Transition(e, "complete", now);
            repository.MarkEventChanged(e);
        }

        return true;
    }, ct);

    /// <summary>Companies paid, nobody checked in and the association was not operating when the event ended: only the
    /// association knows whether it took place, so it waits for its confirmation, also once the association works again.</summary>
    private async Task<bool> CompletesItselfAsync(Event e, IReadOnlyList<EventRegistration> entries, DateTimeOffset now, CancellationToken ct)
    {
        if (!e.PaymentRequired || entries.All(r => r.Status != EventRegistrationStatus.CONFIRMED) || await registrations.AnyAttendanceAsync(e.EventId, ct))
            return true;
        if (await repository.AwaitingOutcomeAsync(e.TenantId, e.EventId, ct))
            return false;
        try
        {
            if (!(await tenants.StandingAsync(e.TenantId, ct)).Interruptions.Any(x => x.Covers(e.EndsAt)))
                return true;
        }
        catch (ExternalDependencyUnavailableException)
        {
            // Unknown is not a decision: the next sweep asks again.
            return false;
        }

        repository.RecordOutcome(e, EventOutcomes.Pending, null, now);
        outbox.Append(CommunityLifecycleMessages.EventOutcomePending(e, now));
        return false;
    }

    private Task<T> WithEventLockAsync<T>(Guid tenant, Guid id, Func<Event, HashSet<Guid>, Task<T>> action, CancellationToken ct) => mutations.InEventLockAsync(tenant, id, async entity =>
    {
        var e = entity ?? throw new BizConnect.CommunityEvent.Application.Common.NotFoundException();
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        var waitlistClosed = new HashSet<Guid>();
        var result = await action(e, waitlistClosed);
        foreach (var r in mutations.ChangedRegistrations(e.EventId))
            outbox.Append(CommunityLifecycleMessages.Registration(e, r, clock.GetUtcNow(), waitlistClosed.Contains(r.RegistrationId) ? CommunityLifecycleMessages.WaitlistClosed : null));
        await mutations.FlushAsync(ct);
        await sender.Send(new PromoteEventWaitlistCommand(e), ct);
        return result;
    }, ct);
}
