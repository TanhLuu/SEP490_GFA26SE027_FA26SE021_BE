
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class MessageReceipt
{
    public Guid MessageId { get; set; }
    public Guid RecipientAccountId { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
