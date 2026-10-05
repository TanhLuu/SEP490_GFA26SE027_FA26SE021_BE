using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class InboxMessage
{
    private InboxMessage()
    {
    }

    public Guid EventId { get; private set; }

    public string EventType { get; private set; } = string.Empty;

    public string ProducerService { get; private set; } = string.Empty;

    public string? AggregateType { get; private set; }

    public Guid? AggregateId { get; private set; }

    public int PayloadVersion { get; private set; }

    public string Payload { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public InboxMessageStatus Status { get; private set; }

    public int RetryCount { get; private set; }

    public string? LastError { get; private set; }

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
        Guard.NotEmpty(eventId, nameof(EventId));
        if (aggregateId.HasValue)
        {
            Guard.NotEmpty(aggregateId.Value, nameof(AggregateId));
        }

        if (payloadVersion < 1)
        {
            throw new DomainValidationException("PayloadVersion must be at least 1.");
        }

        var normalizedPayload = ValidatePayload(payload);
        return new InboxMessage
        {
            EventId = eventId,
            EventType = Guard.Required(eventType, 200, nameof(EventType)),
            ProducerService = Guard.Required(producerService, 100, nameof(ProducerService)),
            AggregateType = Guard.Optional(aggregateType, 100, nameof(AggregateType)),
            AggregateId = aggregateId,
            PayloadVersion = payloadVersion,
            Payload = normalizedPayload,
            OccurredAt = occurredAt.ToUniversalTime(),
            ReceivedAt = receivedAt.ToUniversalTime(),
            Status = InboxMessageStatus.PENDING,
            RetryCount = 0
        };
    }

    public void BeginRetry()
    {
        if (Status != InboxMessageStatus.FAILED)
        {
            throw new DomainValidationException("Only a failed InboxMessage can be retried.");
        }

        Status = InboxMessageStatus.PENDING;
        LastError = null;
    }

    public void MarkProcessed(DateTimeOffset processedAt)
    {
        Status = InboxMessageStatus.PROCESSED;
        ProcessedAt = processedAt.ToUniversalTime();
        LastError = null;
    }

    public void MarkFailed(string? error)
    {
        Status = InboxMessageStatus.FAILED;
        RetryCount++;
        LastError = Guard.Required(error, 2000, nameof(LastError));
    }

    private static string ValidatePayload(string? payload)
    {
        var value = Guard.Required(payload, nameof(Payload));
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
