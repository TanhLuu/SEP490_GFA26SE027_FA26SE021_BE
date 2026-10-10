using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Application.Administration;

public sealed class AdminFault(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

public sealed record SaveEmailConfiguration(Guid? NotificationProviderId, long? Version, string SmtpHost, int SmtpPort,
    SmtpSecurityMode SecurityMode, EmailAuthType AuthType, string? Username, string? Credential,
    string FromEmail, string FromDisplayName, string? ReplyToEmail);
public sealed record ConfigurationVersion(long Version);
public sealed record EmailConfigurationView(Guid EmailConfigurationId, Guid NotificationProviderId, string ProviderCode,
    string SmtpHost, int SmtpPort, SmtpSecurityMode SecurityMode, EmailAuthType AuthType, string? Username,
    bool CredentialConfigured, string FromEmail, string FromDisplayName, string? ReplyToEmail,
    CatalogStatus Status, bool IsDefault, long Version, Guid CreatedByAccountId, Guid? UpdatedByAccountId,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record ConfigurationState(bool Configured, EmailConfigurationView? Configuration);
public sealed record ProviderView(Guid NotificationProviderId, string ProviderCode, string Name, CatalogStatus Status);
public sealed record ValidationView(bool ConfigurationValid, bool ConnectionVerified, string Status, string[] Errors);
public sealed record NewTemplateVersion(string Locale, string SubjectTemplate, string BodyTemplate);
public sealed record ActivateTemplateVersion(Guid? ExpectedActiveVersionId);
public sealed record TemplateVersionView(Guid TemplateVersionId, int VersionNo, NotificationChannel Channel, string Locale,
    string? SubjectTemplate, string BodyTemplate, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset? ActivatedAt);
public sealed record TemplateView(Guid NotificationTemplateId, string Code, string Name, CatalogStatus Status,
    string[] AllowedPlaceholders, string[] RequiredPlaceholders, TemplateVersionView[] Versions);

public interface INotificationAdministration
{
    Task<ConfigurationState> GetConfiguration(CancellationToken ct);
    Task<ProviderView[]> GetProviders(CancellationToken ct);
    Task<EmailConfigurationView> SaveConfiguration(SaveEmailConfiguration request, Guid actor, CancellationToken ct);
    Task<EmailConfigurationView> SetConfigurationActive(ConfigurationVersion request, Guid actor, bool active, CancellationToken ct);
    Task<ValidationView> ValidateConfiguration(CancellationToken ct);
    Task<TemplateView[]> GetTemplates(CancellationToken ct);
    Task<TemplateView> GetTemplate(Guid templateId, CancellationToken ct);
    Task<TemplateVersionView> CreateTemplateVersion(Guid templateId, NewTemplateVersion request, CancellationToken ct);
    Task<TemplateVersionView> SetTemplateVersionActive(Guid templateId, Guid versionId, ActivateTemplateVersion request, CancellationToken ct);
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
