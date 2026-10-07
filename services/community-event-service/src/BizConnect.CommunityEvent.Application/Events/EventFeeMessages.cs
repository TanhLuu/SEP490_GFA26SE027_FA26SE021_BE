using System.Text.Json;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.Events;

// Service-owned v1 proposal for an authenticated Billing adapter; no public HTTP ingress.
public sealed record EventFeeNotice(Guid IntegrationEventId, string Kind, int PayloadVersion,
    Guid TenantId, Guid EventId, Guid RegistrationId, Guid AccountId, Guid CompanyId,
    Guid? BillingInvoiceId, DateTimeOffset OccurredAt);

public static class EventFeeMessages
{
    public static OutboxMessage Request(Event e, EventRegistration r)
    {
        var payload = IntegrationPayload.Serialize(JsonSerializer.SerializeToElement(new
        {
            e.EventId,
            r.RegistrationId,
            e.TenantId,
            r.AccountId,
            r.CompanyId,
            SourceReference = r.RegistrationId,
            IdempotencyKey = r.RegistrationId,
            OccurredAt = r.RegisteredAt,
            PayloadVersion = 1
        }));
        return OutboxMessage.CreatePending(new(Guid.NewGuid(), "EventFeeInvoiceRequested", 1, payload,
            r.RegisteredAt, "EventRegistration", r.RegistrationId));
    }
}

