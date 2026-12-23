using System.Text.Json.Serialization;
using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Application.Features.EmailDeliveries;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EmailVariable(string Name, string? Value)
{
    public override string ToString() => "Transient template variable";
}
public sealed record EmailDeliveryRequest(Guid RequestId, string TemplateCode, Guid? RecipientAccountId,
    string RecipientEmail, string? RecipientDisplayName, IReadOnlyList<EmailVariable> TemplateVariables, Guid? CorrelationId = null)
{
    public override string ToString() => $"Email delivery request {RequestId:D}";
}
/// <summary>Replayed: the stored result of an earlier call with the same request id; nothing was sent by this one.</summary>
public sealed record EmailDeliveryResult(Guid RequestId, Guid? DeliveryAttemptId, DeliveryStatus? Status, string Code, bool Replayed = false)
{
    public bool Accepted => Status == DeliveryStatus.SENT;
}

public enum TransportCategory { Success, AuthenticationFailed, ConnectionFailed, TlsFailed, Timeout, CredentialInvalid, EncryptionUnavailable, ProviderError, Cancelled, Rejected }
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
        TransportCategory.Rejected => "SMTP_MESSAGE_REJECTED",
        _ => "SMTP_PROVIDER_ERROR"
    };
}

/// <summary>Operation-local snapshot of persisted configuration. Only the transport can decrypt the envelope.</summary>
public sealed record EmailConnection(Guid ConfigurationId, Guid ProviderId, string Host, int Port, SmtpSecurityMode SecurityMode,
    EmailAuthType AuthType, string? Username, [property: JsonIgnore] byte[]? CredentialCiphertext,
    [property: JsonIgnore] string? CredentialKeyVersion, string FromEmail, string FromDisplayName, string? ReplyToEmail)
{
    public override string ToString() => $"Email connection {ConfigurationId:D}";

    public static EmailConnection From(EmailConfiguration config) => new(config.EmailConfigurationId, GlobalSmtp.ProviderId,
        config.SmtpHost, config.SmtpPort, config.SecurityMode, config.AuthType, config.Username,
        config.CredentialCiphertext?.ToArray(), config.CredentialKeyVersion, config.FromEmail, config.FromDisplayName, config.ReplyToEmail);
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

public sealed record ActiveEmailTemplate(string TopicCode, Guid TemplateId, Guid VersionId, string Code, string Subject, string Body);
public sealed record DeliveryIdentity(Guid RequestId, Guid? RecipientAccountId, string TemplateCode);
public sealed record DeliveryClaim(Guid RequestId, Guid? RecipientAccountId, string TemplateCode,
    string TopicCode, Guid TemplateVersionId);

/// <summary>Persistence accepts only safe logical metadata, never recipient address, variables, action URL or rendered content.</summary>
public interface IEmailDeliveryStore
{
    Task<EmailDeliveryResult?> FindAsync(DeliveryIdentity identity, CancellationToken ct);
    /// <summary>The ACTIVE platform sender configuration, or null when none is active.</summary>
    Task<EmailConfiguration?> GetActiveConfigurationAsync(CancellationToken ct);
    Task<ActiveEmailTemplate> GetActiveTemplateAsync(string logicalCode, CancellationToken ct);
    Task<(Guid? ClaimedAttemptId, EmailDeliveryResult? Existing)> ClaimAsync(DeliveryClaim claim, CancellationToken ct);
    Task CompleteAsync(Guid attemptId, EmailTransportResult transportResult, CancellationToken ct);
}

/// <summary>Body of an internal delivery call or broker message. CorrelationId is the caller's trace id.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class InternalEmailDelivery
{
    public Guid RequestId { get; init; }
    public string TemplateCode { get; init; } = "";
    public Guid? RecipientAccountId { get; init; }
    public string RecipientEmail { get; init; } = "";
    public string? RecipientDisplayName { get; init; }
    public IReadOnlyList<EmailVariable> TemplateVariables { get; init; } = [];
    public string CorrelationId { get; init; } = "";
    public override string ToString() => "Transient internal email request (content omitted)";
}
