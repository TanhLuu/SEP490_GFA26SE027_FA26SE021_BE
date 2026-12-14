using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
public sealed class HandleEventFeePaymentVerifiedCommandHandler(IEventRegistrationStore registrationStore, IEventInboxStore inboxStore, TimeProvider clock, IEventMutationStore mutations, ISender sender, IOutboxStore outbox) : IRequestHandler<HandleEventFeePaymentVerifiedCommand>
{
    public Task Handle(HandleEventFeePaymentVerifiedCommand message, CancellationToken ct)
    {
        var notice = message.Notice;
        return ApplyBillingNoticeAsync(notice, "EventFeePaymentVerified", async (e, registration) =>
        {
            // Late payment is retained for reconciliation, never revives a cancelled registration/event.
            if (registration.BillingInvoiceId != notice.BillingInvoiceId)
                throw new ConflictException();
            if (registration.Status != EventRegistrationStatus.CANCELLED && e.Status != EventStatus.CANCELLING && e.Status != EventStatus.CANCELLED)
                EventRegistrationRules.ConfirmVerifiedPayment(registration, e, notice.BillingInvoiceId!.Value, await registrationStore.OccupiedAsync(e.EventId, ct));
        }, ct);
    }

    private async Task ApplyBillingNoticeAsync(EventFeeNotice notice, string expectedKind, Func<Event, EventRegistration, Task> apply, CancellationToken ct)
    {
        if (notice.Kind != expectedKind)
            throw new ArgumentException("Billing command kind mismatch.");
        if (notice.IntegrationEventId == Guid.Empty || notice.PayloadVersion != 1 || notice.TenantId == Guid.Empty || notice.EventId == Guid.Empty || notice.RegistrationId == Guid.Empty || notice.AccountId == Guid.Empty || notice.CompanyId == Guid.Empty || notice.BillingInvoiceId == Guid.Empty || notice.Kind is not ("EventFeeInvoiceCreated" or "EventFeePaymentVerified" or "EventFeeInvoiceRejected" or "EventFeePaymentFailed"))
            throw new ArgumentException("Invalid Billing notice.");
        if (notice.Kind != "EventFeeInvoiceRejected" && notice.BillingInvoiceId is null)
            throw new ArgumentException("Invoice reference required.");
        if (notice.Kind == "EventFeeInvoiceRejected" && notice.BillingInvoiceId is not null)
            throw new ArgumentException("Rejected invoice request has no invoice reference.");
        var payload = IntegrationPayload.Serialize(JsonSerializer.SerializeToElement(notice));
        await WithEventLockAsync(notice.TenantId, notice.EventId, async e =>
        {
            var prior = await inboxStore.FindInboxAsync(notice.IntegrationEventId, ct);
            if (prior is not null)
            {
                // Same delivery ID cannot be rebound to another payload/context.
                if (prior.ProducerService != "billing-payment-service" || prior.EventType != notice.Kind || prior.AggregateId != notice.RegistrationId || prior.PayloadVersion != 1 || JsonSerializer.Deserialize<EventFeeNotice>(prior.Payload) != notice || prior.Status != InboxStatus.PROCESSED)
                    throw new ConflictException();
                return true;
            }

            var r = await registrationStore.RegistrationByIdAsync(e.EventId, notice.RegistrationId, ct) ?? throw new NotFoundException();
            if (!e.PaymentRequired || r.AccountId != notice.AccountId || r.CompanyId != notice.CompanyId)
                throw new ConflictException();
            await apply(e, r);
            var now = clock.GetUtcNow();
            var inbox = InboxMessageRules.Receive(new(notice.IntegrationEventId, notice.Kind, 1, payload, notice.OccurredAt, "EventRegistration", notice.RegistrationId), "billing-payment-service", now);
            InboxMessageRules.MarkProcessed(inbox, now);
            inboxStore.AddInbox(inbox);
            return true;
        }, ct);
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
