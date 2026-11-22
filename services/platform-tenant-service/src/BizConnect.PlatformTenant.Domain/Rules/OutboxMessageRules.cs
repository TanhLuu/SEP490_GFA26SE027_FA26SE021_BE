using System.Text.Json;

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Domain.Rules;

public static class OutboxMessageRules
{
    public static void Claim(this OutboxMessage outboxMessage, Guid claimToken, DateTimeOffset now, TimeSpan leaseDuration)
    {
        Guard.NotEmpty(claimToken, nameof(outboxMessage.ClaimToken));
        if (leaseDuration <= TimeSpan.Zero)
            throw new DomainValidationException("Lease duration must be positive.");
        if (outboxMessage.Status == OutboxMessageStatus.PUBLISHED
            || (outboxMessage.Status == OutboxMessageStatus.FAILED && !outboxMessage.NextAttemptAt.HasValue)
            || outboxMessage.NextAttemptAt > now
            || (outboxMessage.ClaimToken.HasValue && (!outboxMessage.LeaseUntil.HasValue || outboxMessage.LeaseUntil > now)))
            throw new DomainValidationException("Outbox message is not claimable.");
        outboxMessage.ClaimToken = claimToken;
        outboxMessage.LeaseUntil = now.ToUniversalTime().Add(leaseDuration);
    }
    private static void ClearClaim(this OutboxMessage outboxMessage)
    {
        outboxMessage.ClaimToken = null;
        outboxMessage.LeaseUntil = null;
    }
    public static OutboxMessage Create(
        Guid eventId,
        string? eventType,
        string? aggregateType,
        Guid? aggregateId,
        int payloadVersion,
        string? payload,
        DateTimeOffset occurredAt)
    {
        Guard.NotEmpty(eventId, nameof(OutboxMessage.EventId));
        if (aggregateId.HasValue)
        {
            Guard.NotEmpty(aggregateId.Value, nameof(OutboxMessage.AggregateId));
        }

        if (payloadVersion < 1)
        {
            throw new DomainValidationException("PayloadVersion must be at least 1.");
        }

        return new OutboxMessage
        {
            EventId = eventId,
            EventType = Guard.Required(eventType, 200, nameof(OutboxMessage.EventType)),
            AggregateType = Guard.Optional(aggregateType, 100, nameof(OutboxMessage.AggregateType)),
            AggregateId = aggregateId,
            PayloadVersion = payloadVersion,
            Payload = ValidatePayload(payload),
            OccurredAt = occurredAt.ToUniversalTime(),
            Status = OutboxMessageStatus.PENDING,
            RetryCount = 0
        };
    }
    public static void MarkFailed(this OutboxMessage outboxMessage, 
        string? error,
        DateTimeOffset failedAt,
        TimeSpan retryDelay)
    {
        if (retryDelay < TimeSpan.Zero)
        {
            throw new DomainValidationException("Retry delay cannot be negative.");
        }

        outboxMessage.Status = OutboxMessageStatus.FAILED;
        outboxMessage.RetryCount++;
        outboxMessage.LastError = Guard.Required(error, 2000, nameof(outboxMessage.LastError));
        outboxMessage.NextAttemptAt = failedAt.ToUniversalTime().Add(retryDelay);
        outboxMessage.ClearClaim();
    }
    private static string ValidatePayload(string? payload)
    {
        var value = Guard.Required(payload, nameof(OutboxMessage.Payload));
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
