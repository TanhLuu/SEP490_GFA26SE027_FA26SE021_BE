using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Integration;
public sealed class InboxMessage
{
    private InboxMessage()
    {
    }

    public Guid EventId { get; private set; }
    public string EventType { get; private set; } = null!;
    public string ProducerService { get; private set; } = null!;
    public string? AggregateType { get; private set; }
    public Guid? AggregateId { get; private set; }
    public int PayloadVersion { get; private set; }
    public string Payload { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public InboxStatus Status { get; private set; } = InboxStatus.PENDING;
    public int RetryCount { get; private set; }
    public string? LastError { get; private set; }

    public static InboxMessage Receive(MessageData data, string producerService, DateTimeOffset receivedAt)
    {
        data.Validate();
        MessageData.Text(producerService, 100);
        return new InboxMessage
        {
            EventId = data.EventId,
            EventType = data.EventType,
            PayloadVersion = data.PayloadVersion,
            Payload = data.Payload,
            OccurredAt = data.OccurredAt.ToUniversalTime(),
            AggregateType = data.AggregateType,
            AggregateId = data.AggregateId,
            ProducerService = producerService,
            ReceivedAt = receivedAt.ToUniversalTime()
        };
    }

    public void MarkProcessed(DateTimeOffset at)
    {
        if (Status == InboxStatus.PROCESSED)
            return;
        if (at < ReceivedAt)
            throw new ArgumentException("Completion precedes message creation.");
        Status = InboxStatus.PROCESSED;
        ProcessedAt = at.ToUniversalTime();
        LastError = null;
    }

    // Pass a sanitized diagnostic code, never a payload, credential or raw exception.
    public void MarkFailed(string error)
    {
        if (Status == InboxStatus.PROCESSED)
            throw new InvalidOperationException("Completed messages are terminal.");
        MessageData.Text(error, 2000);
        Status = InboxStatus.FAILED;
        RetryCount++;
        LastError = error;
    }
}
