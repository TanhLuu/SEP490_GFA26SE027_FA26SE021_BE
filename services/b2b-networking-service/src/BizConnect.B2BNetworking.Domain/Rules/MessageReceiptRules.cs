using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MessageReceiptRules
{
    public static MessageReceipt Create(Guid message, Guid account)
    {
        if (message == Guid.Empty || account == Guid.Empty) throw new MessagingRuleViolation("INVALID_MESSAGE_RECEIPT");
        return new() { MessageId = message, RecipientAccountId = account };
    }
    public static void Acknowledge(this MessageReceipt messageReceipt, bool read, DateTimeOffset now)
    {
        messageReceipt.DeliveredAt ??= now.ToUniversalTime();
        if (read && messageReceipt.ReadAt is null) messageReceipt.ReadAt = now < messageReceipt.DeliveredAt ? messageReceipt.DeliveredAt : now.ToUniversalTime();
    }
}
