using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class Connection
{
    public Guid ConnectionId { get; set; }
    public Guid CompanyAId { get; set; }
    public Guid CompanyBId { get; set; }
    public Guid RequestedByCompanyId { get; set; }
    public ConnectionStatus Status { get; set; } = ConnectionStatus.PENDING;
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? ConnectedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public Guid? BlockedByCompanyId { get; set; }
    public long Version { get; set; }
}
