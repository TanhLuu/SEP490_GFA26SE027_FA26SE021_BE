using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class OutboxMessageRules
{
    public static OutboxMessage CreatePending(MessageData data)
    {
        data.Validate();
        // Persist a versioned JSON document, never an arbitrary object graph.
        return new OutboxMessage
        {
            EventId = data.EventId,
            EventType = data.EventType,
            PayloadVersion = data.PayloadVersion,
            Payload = data.Payload,
            OccurredAt = data.OccurredAt.ToUniversalTime(),
            AggregateType = data.AggregateType,
            AggregateId = data.AggregateId
        };
    }

    public static void MarkPublished(OutboxMessage entity, DateTimeOffset at)
    {
        if (entity.Status == OutboxStatus.PUBLISHED)
            return;
        if (at < entity.OccurredAt)
            throw new ArgumentException("Completion precedes message creation.");
        entity.Status = OutboxStatus.PUBLISHED;
        entity.PublishedAt = at.ToUniversalTime();
        entity.LastError = null;
        entity.NextAttemptAt = null;
    }

    // Pass a sanitized diagnostic code, never a payload, credential or raw exception.
    public static void MarkFailed(OutboxMessage entity, string error)
    {
        if (entity.Status == OutboxStatus.PUBLISHED)
            throw new InvalidOperationException("Completed messages are terminal.");
        MessageData.Text(error, 2000);
        entity.Status = OutboxStatus.FAILED;
        entity.RetryCount++;
        entity.LastError = error;
    }

    public static void ScheduleRetry(OutboxMessage entity, string error, DateTimeOffset now)
    {
        OutboxMessageRules.MarkFailed(entity, error);
        entity.NextAttemptAt = now.ToUniversalTime().AddSeconds(Math.Min(3600, 10 * Math.Pow(2, Math.Min(entity.RetryCount, 8))));
    }

    /// <summary>Not a failure: the message waits for a condition that is checked again after <paramref name="delay"/>, however long it takes.</summary>
    public static void Postpone(OutboxMessage entity, string reason, DateTimeOffset now, TimeSpan delay)
    {
        if (entity.Status == OutboxStatus.PUBLISHED)
            throw new InvalidOperationException("Completed messages are terminal.");
        MessageData.Text(reason, 2000);
        entity.Status = OutboxStatus.FAILED;
        entity.LastError = reason;
        entity.NextAttemptAt = now.ToUniversalTime() + delay;
    }
}
