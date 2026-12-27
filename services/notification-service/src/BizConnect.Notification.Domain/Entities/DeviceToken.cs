using System.Text.Json.Serialization;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

public sealed class DeviceToken
{
    public Guid DeviceTokenId { get; set; }
    public Guid AccountId { get; set; }
    /// <summary>IAM session the phone registered from; null for registrations older than this field.</summary>
    public Guid? SessionId { get; set; }
    public DevicePlatform Platform { get; set; }
    [JsonIgnore] public byte[] TokenCiphertext { get; set; } = [];
    [JsonIgnore] public byte[] TokenHash { get; set; } = [];
    public DeviceTokenStatus Status { get; set; } = DeviceTokenStatus.ACTIVE;
    public DateTimeOffset LastSeenAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
