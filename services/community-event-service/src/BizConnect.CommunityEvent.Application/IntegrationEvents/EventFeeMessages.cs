using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.IntegrationEvents;
public static class EventFeeMessages
{
    public static OutboxMessage Request(Event e, EventRegistration r)
    {
        var payload = IntegrationPayload.Serialize(JsonSerializer.SerializeToElement(new { e.EventId, r.RegistrationId, e.TenantId, r.AccountId, r.CompanyId, SourceReference = r.RegistrationId, IdempotencyKey = r.RegistrationId, OccurredAt = r.RegisteredAt, PayloadVersion = 1 }));
        return OutboxMessageRules.CreatePending(new(Guid.NewGuid(), "EventFeeInvoiceRequested", 1, payload, r.RegisteredAt, "EventRegistration", r.RegistrationId));
    }
}
