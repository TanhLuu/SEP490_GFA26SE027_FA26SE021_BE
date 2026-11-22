using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Application.Features.EmailConfigurations;

public sealed record SaveEmailConfiguration(Guid? NotificationProviderId, long? Version, string SmtpHost, int SmtpPort,
    SmtpSecurityMode SecurityMode, EmailAuthType AuthType, string? Username, string? Credential,
    string FromEmail, string FromDisplayName, string? ReplyToEmail);
public sealed record ConfigurationVersion(long Version);
public sealed record EmailConfigurationView(Guid EmailConfigurationId, Guid NotificationProviderId, string ProviderCode,
    string SmtpHost, int SmtpPort, SmtpSecurityMode SecurityMode, EmailAuthType AuthType, string? Username,
    bool CredentialConfigured, string FromEmail, string FromDisplayName, string? ReplyToEmail,
    CatalogStatus Status, bool IsDefault, long Version, Guid CreatedByAccountId, Guid? UpdatedByAccountId,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static EmailConfigurationView From(EmailConfiguration e) => new(e.EmailConfigurationId, GlobalSmtp.ProviderId,
        GlobalSmtp.ProviderCode, e.SmtpHost, e.SmtpPort, e.SecurityMode, e.AuthType, e.Username, e.CredentialCiphertext is not null,
        e.FromEmail, e.FromDisplayName, e.ReplyToEmail, e.Status, e.IsDefault, e.Version, e.CreatedByAccountId,
        e.UpdatedByAccountId, e.CreatedAt, e.UpdatedAt);
}
public sealed record ConfigurationState(bool Configured, EmailConfigurationView? Configuration);
public sealed record ValidationView(bool ConfigurationValid, bool ConnectionVerified, string Status, string[] Errors);

/// <summary>The single platform SMTP configuration row.</summary>
public interface IEmailConfigurationStore
{
    /// <summary>Runs the work in one transaction holding the notification administration lock.</summary>
    Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct);
    /// <summary>The active configuration, otherwise the most recently updated one; tracked for changes.</summary>
    Task<EmailConfiguration?> CurrentAsync(CancellationToken ct);
    void Add(EmailConfiguration configuration);
    /// <summary>Saves tracked changes; a stale version becomes 409 CONCURRENCY_CONFLICT.</summary>
    Task SaveAsync(CancellationToken ct);
}

public interface ICredentialKeySource
{
    string CurrentVersion { get; }
    byte[] GetKey(string version);
}
public sealed record ProtectedCredential(byte[] Ciphertext, string KeyVersion);
public interface ICredentialCipher
{
    ProtectedCredential Protect(string plaintext, Guid configurationId);
    string Unprotect(byte[] ciphertext, string keyVersion, Guid configurationId);
}
