using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class Conversation
{
    public Guid ConversationId { get; set; }
    public Guid ConnectionId { get; set; }
    public Guid CompanyAId { get; set; }
    public Guid CompanyBId { get; set; }
    public ConversationStatus Status { get; set; } = ConversationStatus.ACTIVE;
    public DateTimeOffset CreatedAt { get; set; }
}
