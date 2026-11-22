using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class Message
{
    public Guid MessageId { get; set; }
    public long Sequence { get; set; }
    public Guid ConversationId { get; set; }
    public Guid SenderAccountId { get; set; }
    public Guid SenderCompanyId { get; set; }
    public MessageType MessageType { get; set; }
    public string? Content { get; set; }
    public DateTimeOffset SentAt { get; set; }
}
