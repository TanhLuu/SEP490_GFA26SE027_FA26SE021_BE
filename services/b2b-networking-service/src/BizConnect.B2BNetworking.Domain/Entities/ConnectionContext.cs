using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class ConnectionContext
{
    public Guid ConnectionContextId { get; set; }
    public Guid ConnectionId { get; set; }
    public Guid? TenantId { get; set; }
    public ConnectionSourceType SourceType { get; set; }
    public Guid? SourceRefId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
