using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;

namespace BizConnect.PlatformTenant.Domain.Entities;

public sealed class OutboxMessage
{
    private OutboxMessage()
    {
    }

    public Guid EventId { get; private set; }

    public string EventType { get; private set; } = string.Empty;

    public string? AggregateType { get; private set; }

    public Guid? AggregateId { get; private set; }

    public int PayloadVersion { get; private set; }

    public string Payload { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public OutboxMessageStatus Status { get; private set; }

    public int RetryCount { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset? NextAttemptAt { get; private set; }

    public Guid? ClaimToken { get; private set; }

    public DateTimeOffset? LeaseUntil { get; private set; }

    public void Claim(Guid claimToken, DateTimeOffset now, TimeSpan leaseDuration)
    {
        Guard.NotEmpty(claimToken, nameof(ClaimToken));
        if (leaseDuration <= TimeSpan.Zero)
            throw new DomainValidationException("Lease duration must be positive.");
        if (Status == OutboxMessageStatus.PUBLISHED
            || (Status == OutboxMessageStatus.FAILED && !NextAttemptAt.HasValue)
            || NextAttemptAt > now
            || (ClaimToken.HasValue && (!LeaseUntil.HasValue || LeaseUntil > now)))
            throw new DomainValidationException("Outbox message is not claimable.");
        ClaimToken = claimToken;
        LeaseUntil = now.ToUniversalTime().Add(leaseDuration);
    }

    private void ClearClaim()
    {
        ClaimToken = null;
        LeaseUntil = null;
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
        Guard.NotEmpty(eventId, nameof(EventId));
        if (aggregateId.HasValue)
        {
            Guard.NotEmpty(aggregateId.Value, nameof(AggregateId));
        }

        if (payloadVersion < 1)
        {
            throw new DomainValidationException("PayloadVersion must be at least 1.");
        }

        return new OutboxMessage
        {
            EventId = eventId,
            EventType = Guard.Required(eventType, 200, nameof(EventType)),
            AggregateType = Guard.Optional(aggregateType, 100, nameof(AggregateType)),
            AggregateId = aggregateId,
            PayloadVersion = payloadVersion,
            Payload = ValidatePayload(payload),
            OccurredAt = occurredAt.ToUniversalTime(),
            Status = OutboxMessageStatus.PENDING,
            RetryCount = 0
        };
    }

    public void MarkPublished(DateTimeOffset publishedAt)
    {
        Status = OutboxMessageStatus.PUBLISHED;
        PublishedAt = publishedAt.ToUniversalTime();
        NextAttemptAt = null;
        LastError = null;
        ClearClaim();
    }

    public void MarkFailed(
        string? error,
        DateTimeOffset failedAt,
        TimeSpan retryDelay)
    {
        if (retryDelay < TimeSpan.Zero)
        {
            throw new DomainValidationException("Retry delay cannot be negative.");
        }

        Status = OutboxMessageStatus.FAILED;
        RetryCount++;
        LastError = Guard.Required(error, 2000, nameof(LastError));
        NextAttemptAt = failedAt.ToUniversalTime().Add(retryDelay);
        ClearClaim();
    }

    public void MarkTerminalFailure(string? error)
    {
        LastError = Guard.Required(error, 2000, nameof(LastError));
        Status = OutboxMessageStatus.FAILED;
        RetryCount++;
        // FAILED without a next attempt is terminal; the record remains available for operations.
        NextAttemptAt = null;
        ClearClaim();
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
