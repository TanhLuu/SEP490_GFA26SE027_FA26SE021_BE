using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MessageRules
{
    public static Message Send(Guid conversation, Guid account, Guid company, string type, string? content,
        int verifiedAttachmentCount, int contentLimit, DateTimeOffset now)
    {
        if (conversation == Guid.Empty || account == Guid.Empty || company == Guid.Empty ||
            !DomainEnum.TryParse<MessageType>(type, out var messageType) || messageType is not (MessageType.TEXT or MessageType.FILE) ||
            contentLimit < 1 || content?.Length > contentLimit ||
            messageType == MessageType.TEXT && (string.IsNullOrWhiteSpace(content) || verifiedAttachmentCount != 0) ||
            messageType == MessageType.FILE && verifiedAttachmentCount < 1 ||
            content?.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) == true)
            throw new MessagingRuleViolation("INVALID_MESSAGE");
        return new()
        {
            MessageId = Guid.NewGuid(),
            ConversationId = conversation,
            SenderAccountId = account,
            SenderCompanyId = company,
            MessageType = messageType,
            Content = content,
            SentAt = now.ToUniversalTime()
        };
    }
}
