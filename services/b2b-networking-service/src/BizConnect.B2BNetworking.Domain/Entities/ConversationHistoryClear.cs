
namespace BizConnect.B2BNetworking.Domain.Entities;

/// <summary>A participant's immutable clear operation. The messages and the other participant's view remain intact.</summary>
public sealed class ConversationHistoryClear
{
    public Guid RequestId { get; init; }
    public Guid ConversationId { get; init; }
    public Guid AccountId { get; init; }
    public long ThroughSequence { get; init; }
    public DateTimeOffset ClearedAt { get; init; }
}
