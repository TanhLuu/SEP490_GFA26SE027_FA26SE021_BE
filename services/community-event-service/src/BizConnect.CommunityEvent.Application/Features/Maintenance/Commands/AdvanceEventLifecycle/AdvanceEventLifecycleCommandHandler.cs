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
public sealed class AdvanceEventLifecycleCommandHandler(IEventStore repository, IEventRegistrationStore registrations, IEventBillingClient billing, IEventMutationStore mutations, IOutboxStore outbox, ISender sender, TimeProvider clock) : IRequestHandler<AdvanceEventLifecycleCommand, bool>
{
    public Task<bool> Handle(AdvanceEventLifecycleCommand command, CancellationToken ct) => WithEventLockAsync(command.TenantId, command.EventId, async e =>
    {
        var now = command.Now;
        if (e.Status == EventStatus.OPEN && (now >= e.StartsAt || e.RegistrationClosesAt <= now))
        {
            EventRules.Transition(e, "close", now);
            repository.MarkEventChanged(e);
        }

        foreach (var r in (await registrations.LifecycleRegistrationsAsync(e.EventId, ct)).Where(r => r.Status == EventRegistrationStatus.PENDING_PAYMENT && (r.HoldExpiresAt ?? r.RegisteredAt.AddMinutes(15)) <= now))
        {
            try
            {
                if (r.BillingInvoiceId is not null)
                {
                    var invoice = await billing.InvoiceAsync(e.TenantId, r.RegistrationId, ct);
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
            { /* Money collected or provider still processing: keep the reserved seat. */
            }
        }

        return true;
    }, ct);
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
