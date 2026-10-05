using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.Domain.Entities;

public sealed class Device
{
    public Guid DeviceId { get; set; }
    public Guid AccountId { get; set; }
    public required byte[] DeviceIdentifierHash { get; set; }
    public string? DeviceName { get; set; }
    public string? Platform { get; set; }
    public string? Browser { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
