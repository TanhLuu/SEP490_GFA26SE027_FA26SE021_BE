using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class ConversationRules
{
    public static Conversation Open(Connection connection, Guid company, DateTimeOffset now)
    {
        if (!connection.Pair().Contains(company)) throw new MessagingRuleViolation("CONVERSATION_PARTICIPANT_REQUIRED");
        if (connection.Status != ConnectionStatus.CONNECTED) throw new MessagingRuleViolation("CONNECTION_NOT_CONNECTED", true);
        return new()
        {
            ConversationId = Guid.NewGuid(),
            ConnectionId = connection.ConnectionId,
            CompanyAId = connection.CompanyAId,
            CompanyBId = connection.CompanyBId,
            CreatedAt = now.ToUniversalTime()
        };
    }
    public static void Close(this Conversation conversation) => conversation.Status = ConversationStatus.CLOSED;
    public static void Reopen(this Conversation conversation, Connection connection)
    {
        if (connection.ConnectionId != conversation.ConnectionId || connection.CompanyAId != conversation.CompanyAId || connection.CompanyBId != conversation.CompanyBId || connection.Status != ConnectionStatus.CONNECTED)
            throw new MessagingRuleViolation("CONNECTION_NOT_CONNECTED", true);
        conversation.Status = ConversationStatus.ACTIVE;
    }
}
