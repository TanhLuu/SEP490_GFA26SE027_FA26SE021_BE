using BizConnect.CommunityEvent.Domain;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.Events;

// Reusable envelope validation, Inbox deduplication and atomic registration transaction.
// Only the trusted Billing adapter may supply these notices; no public ingress.
public sealed class EventFeeInboxProcessor(IEventRepository repository, TimeProvider clock)
{
    public async Task ProcessAsync(EventFeeNotice notice, string expectedKind,
        Func<Event, EventRegistration, Task> apply, CancellationToken ct)
    {
        if (notice.Kind != expectedKind) throw new ArgumentException("Billing command kind mismatch.");
        if (notice.IntegrationEventId == Guid.Empty || notice.PayloadVersion != 1 || notice.TenantId == Guid.Empty ||
            notice.EventId == Guid.Empty || notice.RegistrationId == Guid.Empty || notice.AccountId == Guid.Empty || notice.CompanyId == Guid.Empty ||
            notice.BillingInvoiceId == Guid.Empty || notice.Kind is not ("EventFeeInvoiceCreated" or "EventFeePaymentVerified" or "EventFeeInvoiceRejected" or "EventFeePaymentFailed"))
            throw new ArgumentException("Invalid Billing notice.");
        if (notice.Kind != "EventFeeInvoiceRejected" && notice.BillingInvoiceId is null) throw new ArgumentException("Invoice reference required.");
        if (notice.Kind == "EventFeeInvoiceRejected" && notice.BillingInvoiceId is not null) throw new ArgumentException("Rejected invoice request has no invoice reference.");
        var payload = IntegrationPayload.Serialize(JsonSerializer.SerializeToElement(notice));
        await repository.WithLockedAsync(notice.TenantId, notice.EventId, async e =>
        {
            var prior = await repository.FindInboxAsync(notice.IntegrationEventId, ct);
            if (prior is not null)
            {
                // Same delivery ID cannot be rebound to another payload/context.
                if (prior.ProducerService != "billing-payment-service" || prior.EventType != notice.Kind ||
                    prior.AggregateId != notice.RegistrationId || prior.PayloadVersion != 1 ||
                    JsonSerializer.Deserialize<EventFeeNotice>(prior.Payload) != notice || prior.Status != InboxStatus.PROCESSED)
                    throw new ConflictException();
                return true;
            }
            var r = await repository.RegistrationByIdAsync(e.EventId, notice.RegistrationId, ct) ?? throw new NotFoundException();
            if (!e.PaymentRequired || r.AccountId != notice.AccountId || r.CompanyId != notice.CompanyId) throw new ConflictException();
            await apply(e, r);
            var now = clock.GetUtcNow();
            var inbox = InboxMessage.Receive(new(notice.IntegrationEventId, notice.Kind, 1, payload,
                notice.OccurredAt, "EventRegistration", notice.RegistrationId), "billing-payment-service", now);
            inbox.MarkProcessed(now); repository.AddInbox(inbox);
            return true;
        }, ct);
    }
}
