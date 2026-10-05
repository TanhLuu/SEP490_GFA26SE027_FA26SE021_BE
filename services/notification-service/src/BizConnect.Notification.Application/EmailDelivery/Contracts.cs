using System.Text.Json.Serialization;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Application.EmailDelivery;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EmailVariable(string Name, string? Value)
{
    public override string ToString() => "Transient template variable";
}
public sealed record EmailDeliveryRequest(Guid RequestId, string TemplateCode, string Locale, Guid? RecipientAccountId,
    string RecipientEmail, string? RecipientDisplayName, IReadOnlyList<EmailVariable> TemplateVariables, Guid? CorrelationId = null)
{
    public override string ToString() => $"Email delivery request {RequestId:D}";
}
public sealed record EmailDeliveryResult(Guid RequestId, Guid? DeliveryAttemptId, DeliveryStatus? Status, string Code)
{
    public bool Accepted => Status == DeliveryStatus.SENT;
}
public interface IEmailDeliveryService
{
    Task<EmailDeliveryResult> DeliverEmailAsync(EmailDeliveryRequest request, CancellationToken ct = default);
}

public enum TransportCategory { Success, AuthenticationFailed, ConnectionFailed, TlsFailed, Timeout, CredentialInvalid, EncryptionUnavailable, ProviderError, Cancelled }
public sealed record EmailTransportResult(TransportCategory Category)
{
    public bool Success => Category == TransportCategory.Success;
    public string Code => Category switch
    {
        TransportCategory.Success => "SMTP_SUCCESS",
        TransportCategory.AuthenticationFailed => "SMTP_AUTHENTICATION_FAILED",
        TransportCategory.ConnectionFailed => "SMTP_CONNECTION_FAILED",
        TransportCategory.TlsFailed => "SMTP_TLS_FAILED",
        TransportCategory.Timeout => "SMTP_TIMEOUT",
        TransportCategory.CredentialInvalid => "SMTP_CREDENTIAL_INVALID",
        TransportCategory.EncryptionUnavailable => "CREDENTIAL_ENCRYPTION_UNAVAILABLE",
        TransportCategory.Cancelled => "SMTP_CANCELLED",
        _ => "SMTP_PROVIDER_ERROR"
    };
}

/// <summary>Operation-local snapshot of persisted configuration. Only the transport can decrypt the envelope.</summary>
public sealed record EmailConnection(Guid ConfigurationId, Guid ProviderId, string Host, int Port, SmtpSecurityMode SecurityMode,
    EmailAuthType AuthType, string? Username, [property: JsonIgnore] byte[]? CredentialCiphertext,
    [property: JsonIgnore] string? CredentialKeyVersion, string FromEmail, string FromDisplayName, string? ReplyToEmail)
{
    public override string ToString() => $"Email connection {ConfigurationId:D}";
}
public sealed record TransientEmail(string RecipientEmail, string? RecipientDisplayName,
    [property: JsonIgnore] string Subject, [property: JsonIgnore] string HtmlBody)
{
    public override string ToString() => "Transient email (content omitted)";
}
public interface IEmailTransport
{
    Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct);
    Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct);
}

public sealed record ActiveEmailTemplate(Guid TopicId, Guid TemplateId, Guid VersionId, string Code, string Locale, string Subject, string Body);
public sealed record DeliveryIdentity(Guid RequestId, Guid? RecipientAccountId, string TemplateCode, string Locale);
public sealed record DeliveryClaim(Guid RequestId, Guid? RecipientAccountId, string TemplateCode, string Locale,
    Guid TopicId, Guid TemplateVersionId, Guid ProviderId);

/// <summary>Persistence accepts only safe logical metadata, never recipient address, variables, action URL or rendered content.</summary>
public interface IEmailDeliveryStore
{
    Task<EmailDeliveryResult?> FindAsync(DeliveryIdentity identity, CancellationToken ct);
    Task<EmailConnection> GetActiveConfigurationAsync(CancellationToken ct);
    Task<ActiveEmailTemplate> GetActiveTemplateAsync(string logicalCode, string locale, CancellationToken ct);
    Task<(Guid? ClaimedAttemptId, EmailDeliveryResult? Existing)> ClaimAsync(DeliveryClaim claim, CancellationToken ct);
    Task CompleteAsync(Guid attemptId, EmailTransportResult transportResult, CancellationToken ct);
}
