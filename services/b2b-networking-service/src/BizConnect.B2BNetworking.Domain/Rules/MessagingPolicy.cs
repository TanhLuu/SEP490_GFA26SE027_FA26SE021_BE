using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class MessagingPolicy
{
    public static void RequireLive(ConversationStatus conversation, ConnectionStatus connection)
    {
        if (conversation != ConversationStatus.ACTIVE || connection != ConnectionStatus.CONNECTED)
            throw new MessagingRuleViolation("MESSAGING_RELATIONSHIP_NOT_ACTIVE", true);
    }
    public static bool IsUnread(Guid callerCompany, Guid senderCompany, DateTimeOffset? readAt) =>
        callerCompany != senderCompany && readAt is null;
}
