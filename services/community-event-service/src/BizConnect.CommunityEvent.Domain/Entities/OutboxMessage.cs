using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Integration;
public sealed class OutboxMessage
{
    private OutboxMessage()
    {
    }

    public Guid EventId { get; private set; }
    public string EventType { get; private set; } = null!;
    // Producer is this service; no producer column is needed.
    public string? AggregateType { get; private set; }
    public Guid? AggregateId { get; private set; }
    public int PayloadVersion { get; private set; }
    public string Payload { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    // OccurredAt determines pending ordering.
    public DateTimeOffset? PublishedAt { get; private set; }
    public OutboxStatus Status { get; private set; } = OutboxStatus.PENDING;
    public int RetryCount { get; private set; }
    public string? LastError { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }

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

    public void MarkPublished(DateTimeOffset at)
    {
        if (Status == OutboxStatus.PUBLISHED)
            return;
        if (at < OccurredAt)
            throw new ArgumentException("Completion precedes message creation.");
        Status = OutboxStatus.PUBLISHED;
        PublishedAt = at.ToUniversalTime();
        LastError = null;
        NextAttemptAt = null;
    }

    // Pass a sanitized diagnostic code, never a payload, credential or raw exception.
    public void MarkFailed(string error)
    {
        if (Status == OutboxStatus.PUBLISHED)
            throw new InvalidOperationException("Completed messages are terminal.");
        MessageData.Text(error, 2000);
        Status = OutboxStatus.FAILED;
        RetryCount++;
        LastError = error;
    }

    public void ScheduleRetry(string error, DateTimeOffset now)
    {
        MarkFailed(error);
        NextAttemptAt = now.ToUniversalTime().AddSeconds(Math.Min(3600, 10 * Math.Pow(2, Math.Min(RetryCount, 8))));
    }
}
