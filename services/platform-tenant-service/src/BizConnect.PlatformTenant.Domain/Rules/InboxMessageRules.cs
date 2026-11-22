using System.Text.Json;

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class InboxMessageRules
{
    public static InboxMessage Receive(
        Guid eventId,
        string? eventType,
        string? producerService,
        string? aggregateType,
        Guid? aggregateId,
        int payloadVersion,
        string? payload,
        DateTimeOffset occurredAt,
        DateTimeOffset receivedAt)
    {
        Guard.NotEmpty(eventId, nameof(InboxMessage.EventId));
        if (aggregateId.HasValue)
        {
            Guard.NotEmpty(aggregateId.Value, nameof(InboxMessage.AggregateId));
        }

        if (payloadVersion < 1)
        {
            throw new DomainValidationException("PayloadVersion must be at least 1.");
        }

        var normalizedPayload = ValidatePayload(payload);
        return new InboxMessage
        {
            EventId = eventId,
            EventType = Guard.Required(eventType, 200, nameof(InboxMessage.EventType)),
            ProducerService = Guard.Required(producerService, 100, nameof(InboxMessage.ProducerService)),
            AggregateType = Guard.Optional(aggregateType, 100, nameof(InboxMessage.AggregateType)),
            AggregateId = aggregateId,
            PayloadVersion = payloadVersion,
            Payload = normalizedPayload,
            OccurredAt = occurredAt.ToUniversalTime(),
            ReceivedAt = receivedAt.ToUniversalTime(),
            Status = InboxMessageStatus.PENDING,
            RetryCount = 0
        };
    }
    public static void BeginRetry(this InboxMessage inboxMessage)
    {
        if (inboxMessage.Status != InboxMessageStatus.FAILED)
        {
            throw new DomainValidationException("Only a failed InboxMessage can be retried.");
        }

        inboxMessage.Status = InboxMessageStatus.PENDING;
        inboxMessage.LastError = null;
    }
    public static void MarkProcessed(this InboxMessage inboxMessage, DateTimeOffset processedAt)
    {
        inboxMessage.Status = InboxMessageStatus.PROCESSED;
        inboxMessage.ProcessedAt = processedAt.ToUniversalTime();
        inboxMessage.LastError = null;
    }
    public static void MarkFailed(this InboxMessage inboxMessage, string? error)
    {
        inboxMessage.Status = InboxMessageStatus.FAILED;
        inboxMessage.RetryCount++;
        inboxMessage.LastError = Guard.Required(error, 2000, nameof(inboxMessage.LastError));
    }
    private static string ValidatePayload(string? payload)
    {
        var value = Guard.Required(payload, nameof(InboxMessage.Payload));
        try
        {
            using var _ = JsonDocument.Parse(value);
            return value;
        }
        catch (JsonException exception)
        {
            throw new DomainValidationException("Payload must contain valid JSON.", exception);
        }
    }
}
