using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class ConnectionHistory
{
    public Guid ConnectionHistoryId { get; set; }
    public Guid ConnectionId { get; set; }
    public ConnectionStatus? FromStatus { get; set; }
    public ConnectionStatus ToStatus { get; set; }
    public Guid? ChangedByAccountId { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
