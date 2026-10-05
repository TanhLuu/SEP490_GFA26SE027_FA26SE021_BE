using System.Text.Json.Serialization;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Domain.Entities;

/// <summary>Platform sender configuration. There is no Tenant/Association SMTP model.</summary>
public sealed class EmailConfiguration
{
    public Guid EmailConfigurationId { get; set; }
    public Guid NotificationProviderId { get; set; }
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; }
    public SmtpSecurityMode SecurityMode { get; set; }
    public EmailAuthType AuthType { get; set; }
    public string? Username { get; set; }
    // Transport credentials must be recoverable authenticated ciphertext, unlike hashed IAM passwords.
    // No encryption/master key is stored here; credential crypto uses an external key identified by version.
    [JsonIgnore] public byte[]? CredentialCiphertext { get; set; }
    [JsonIgnore] public string? CredentialKeyVersion { get; set; }
    public string FromEmail { get; set; } = "";
    public string FromDisplayName { get; set; } = "";
    public string? ReplyToEmail { get; set; }
    public CatalogStatus Status { get; set; } = CatalogStatus.INACTIVE;
    public bool IsDefault { get; set; }
    public Guid CreatedByAccountId { get; set; }
    public Guid? UpdatedByAccountId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; }
}
