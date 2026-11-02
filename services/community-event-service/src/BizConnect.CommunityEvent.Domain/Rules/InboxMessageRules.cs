using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Domain.Rules;
public static class InboxMessageRules
{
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

    public static void MarkProcessed(InboxMessage entity, DateTimeOffset at)
    {
        if (entity.Status == InboxStatus.PROCESSED)
            return;
        if (at < entity.ReceivedAt)
            throw new ArgumentException("Completion precedes message creation.");
        entity.Status = InboxStatus.PROCESSED;
        entity.ProcessedAt = at.ToUniversalTime();
        entity.LastError = null;
    }

    // Pass a sanitized diagnostic code, never a payload, credential or raw exception.
    public static void MarkFailed(InboxMessage entity, string error)
    {
        if (entity.Status == InboxStatus.PROCESSED)
            throw new InvalidOperationException("Completed messages are terminal.");
        MessageData.Text(error, 2000);
        entity.Status = InboxStatus.FAILED;
        entity.RetryCount++;
        entity.LastError = error;
    }
}
