
namespace BizConnect.B2BNetworking.Domain.Entities;

public sealed class BusinessNeedScope
{
    public Guid BusinessNeedId { get; set; }
    public Guid TenantId { get; set; }
    public DateTimeOffset AddedAt { get; set; }
}
