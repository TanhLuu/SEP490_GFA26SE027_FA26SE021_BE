using System.Text.Json.Serialization;

namespace BizConnect.Notification.Domain.Entities;

public sealed class FcmConfiguration
{
    public static readonly Guid SingletonId = new("00000000-0000-0000-0000-000000000001");
    public Guid FcmConfigurationId { get; set; } = SingletonId;
    public string ProjectId { get; set; } = "";
    public string ClientEmail { get; set; } = "";
    [JsonIgnore] public byte[] CredentialCiphertext { get; set; } = [];
    public bool IsEnabled { get; set; }
    public long Version { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public Guid? UpdatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
