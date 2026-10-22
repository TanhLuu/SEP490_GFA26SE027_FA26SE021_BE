using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.EmailDelivery;

/// <summary>Deliveries follow the ambient data scope: platform e-mails (IAM, callers without an association) stay in
/// public; one made inside an association scope (e.g. a Company renewal relayed by the broker) is recorded in that
/// association's schema with its TenantId. Catalog, templates and SMTP configuration are shared public tables.</summary>
public sealed class PostgresEmailDeliveryStore(NotificationDbContext db, TimeProvider clock) : IEmailDeliveryStore
{
    private const string Source = "Notification.EmailDelivery";
    public async Task<EmailDeliveryResult?> FindAsync(DeliveryIdentity identity, CancellationToken ct)
    {
        var notification = await db.Notifications.AsNoTracking().SingleOrDefaultAsync(n => n.SourceService == Source && n.SourceEventId == identity.RequestId, ct);
        if (notification is null) return null;
        var recipient = await db.NotificationRecipients.AsNoTracking().SingleAsync(r => r.NotificationId == notification.NotificationId, ct);
        if (recipient.AccountId != identity.RecipientAccountId || notification.TemplateCode != identity.TemplateCode)
            throw new AdminFault(409, "EMAIL_REQUEST_CONFLICT");
        var attempt = await db.DeliveryAttempts.AsNoTracking().SingleAsync(a => a.NotificationRecipientId == recipient.NotificationRecipientId && a.Channel == NotificationChannel.EMAIL, ct);
        return new(identity.RequestId, attempt.DeliveryAttemptId, attempt.Status, attempt.Status switch
        {
            DeliveryStatus.SENT => "SMTP_ACCEPTED",
            DeliveryStatus.PENDING => "EMAIL_DELIVERY_IN_PROGRESS",
            _ => SafeError(attempt.ErrorCode)
        });
    }
    public async Task<EmailConnection> GetActiveConfigurationAsync(CancellationToken ct)
    {
        var config = await db.EmailConfigurations.AsNoTracking().SingleOrDefaultAsync(e => e.Status == CatalogStatus.ACTIVE, ct)
            ?? throw new AdminFault(409, "EMAIL_CONFIGURATION_NOT_ACTIVE");
        AdminValidation.Configuration(config);
        var provider = await db.NotificationProviders.AsNoTracking().SingleOrDefaultAsync(p => p.NotificationProviderId == config.NotificationProviderId && p.NotificationProviderId == GlobalSmtp.ProviderId &&
            p.Channel == NotificationChannel.EMAIL &&
            (p.ProviderCode == GlobalSmtp.ProviderCode || p.ProviderCode == GlobalSmtp.LegacyProviderCode), ct);
        if (provider is null || provider.Status != CatalogStatus.ACTIVE) throw new AdminFault(409, "EMAIL_PROVIDER_INACTIVE");
        return Connection(config);
    }
    public async Task<ActiveEmailTemplate> GetActiveTemplateAsync(string logicalCode, CancellationToken ct)
    {
        var code = DeliveryPolicy.PersistedCode(logicalCode);
        var template = await db.NotificationTemplates.AsNoTracking().SingleOrDefaultAsync(t => t.Code == code, ct)
            ?? throw new AdminFault(404, "EMAIL_TEMPLATE_NOT_FOUND");
        var topic = await db.NotificationTopics.AsNoTracking().SingleAsync(t => t.NotificationTopicId == template.NotificationTopicId, ct);
        if (template.Status != CatalogStatus.ACTIVE || topic.Status != CatalogStatus.ACTIVE) throw new AdminFault(409, "EMAIL_TEMPLATE_INACTIVE");
        var version = await db.NotificationTemplateVersions.AsNoTracking().SingleOrDefaultAsync(v => v.NotificationTemplateId == template.NotificationTemplateId &&
            v.Channel == NotificationChannel.EMAIL && v.IsActive, ct)
            ?? throw new AdminFault(409, "EMAIL_TEMPLATE_VERSION_NOT_ACTIVE");
        return new(template.NotificationTopicId, template.NotificationTemplateId, version.TemplateVersionId, template.Code, version.SubjectTemplate ?? "", version.BodyTemplate);
    }
    public async Task<(Guid? ClaimedAttemptId, EmailDeliveryResult? Existing)> ClaimAsync(DeliveryClaim claim, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // The existing bootstrap/admin lock also serializes the brief durable claim; no SMTP call holds a database lock.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732816, 1)", ct);
        var existing = await FindAsync(new(claim.RequestId, claim.RecipientAccountId, claim.TemplateCode), ct);
        if (existing is not null) return (null, existing);
        var now = clock.GetUtcNow();
        var notification = new NotificationRecord { NotificationId = Guid.NewGuid(), NotificationTopicId = claim.TopicId,
            TemplateCode = claim.TemplateCode, SourceService = Source, SourceEventId = claim.RequestId,
            SourceObjectType = "EmailTemplateVersion", SourceObjectId = claim.TemplateVersionId, CreatedAt = now,
            TenantId = TenantData.Current.System ? null : TenantData.Current.TenantId };
        // AccountId is caller-supplied logical identity, never a fabricated account or an IAM lookup. No address/body is stored.
        var recipient = new NotificationRecipient { NotificationRecipientId = Guid.NewGuid(), NotificationId = notification.NotificationId,
            AccountId = claim.RecipientAccountId ?? throw new InvalidOperationException("Recipient account is required."), CreatedAt = now };
        var attempt = new DeliveryAttempt { DeliveryAttemptId = Guid.NewGuid(), NotificationRecipientId = recipient.NotificationRecipientId,
            Channel = NotificationChannel.EMAIL, NotificationProviderId = claim.ProviderId, AttemptNo = 1, AttemptedAt = now };
        db.Notifications.Add(notification); db.NotificationRecipients.Add(recipient); db.DeliveryAttempts.Add(attempt);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return (attempt.DeliveryAttemptId, null);
    }
    public async Task CompleteAsync(Guid attemptId, EmailTransportResult transportResult, CancellationToken ct)
    {
        var attempt = await db.DeliveryAttempts.SingleAsync(a => a.DeliveryAttemptId == attemptId, ct);
        attempt.Status = transportResult.Success ? DeliveryStatus.SENT : DeliveryStatus.FAILED;
        attempt.ErrorCode = transportResult.Success ? null : transportResult.Code;
        // SMTP acceptance is SENT, not recipient delivery. Never retain server response text, message body or retry payload.
        await db.SaveChangesAsync(ct);
    }
    public static EmailConnection Connection(EmailConfiguration config) => new(config.EmailConfigurationId, config.NotificationProviderId,
        config.SmtpHost, config.SmtpPort, config.SecurityMode, config.AuthType, config.Username,
        config.CredentialCiphertext?.ToArray(), config.CredentialKeyVersion, config.FromEmail, config.FromDisplayName, config.ReplyToEmail);
    private static string SafeError(string? error) => Enum.GetValues<TransportCategory>().Select(c => new EmailTransportResult(c).Code)
        .Contains(error, StringComparer.Ordinal) ? error! : "SMTP_PROVIDER_ERROR";
}
