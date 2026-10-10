using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Infrastructure.EmailDelivery;

namespace BizConnect.Notification.Infrastructure.Administration;

public sealed class NotificationAdministration(NotificationDbContext db, ICredentialCipher cipher, TimeProvider clock, IEmailTransport transport) : INotificationAdministration
{
    public async Task<ConfigurationState> GetConfiguration(CancellationToken ct)
    {
        var current = await Current(ct);
        return new(current is not null, current is null ? null : await View(current, ct));
    }
    public async Task<ProviderView[]> GetProviders(CancellationToken ct) => await db.NotificationProviders.AsNoTracking()
        .Where(p => p.NotificationProviderId == GlobalSmtp.ProviderId && p.Channel == NotificationChannel.EMAIL &&
            (p.ProviderCode == GlobalSmtp.ProviderCode || p.ProviderCode == GlobalSmtp.LegacyProviderCode))
        .Select(p => new ProviderView(p.NotificationProviderId, GlobalSmtp.ProviderCode, p.Name, p.Status)).ToArrayAsync(ct);
    public async Task<EmailConfigurationView> SaveConfiguration(SaveEmailConfiguration request, Guid actor, CancellationToken ct)
    {
        AdminValidation.RawConfiguration(request);
        await using var tx = await Lock(ct);
        var current = await Current(ct);
        if (current is null && request.Version is not null || current is not null && current.Version != request.Version)
            throw new AdminFault(409, "CONCURRENCY_CONFLICT");
        var provider = await Provider(request.NotificationProviderId ?? GlobalSmtp.ProviderId, ct);
        AdminValidation.Replacement(request.Credential);
        var now = clock.GetUtcNow();
        var entity = current ?? new EmailConfiguration { EmailConfigurationId = Guid.NewGuid(), CreatedByAccountId = actor,
            CreatedAt = now, Status = CatalogStatus.INACTIVE, IsDefault = true };
        entity.NotificationProviderId = provider.NotificationProviderId;
        entity.SmtpHost = request.SmtpHost?.Trim() ?? ""; entity.SmtpPort = request.SmtpPort;
        entity.SecurityMode = request.SecurityMode; entity.AuthType = request.AuthType;
        entity.Username = request.Username?.Trim(); entity.FromEmail = request.FromEmail?.Trim() ?? "";
        entity.FromDisplayName = request.FromDisplayName?.Trim() ?? ""; entity.ReplyToEmail = request.ReplyToEmail?.Trim();
        entity.UpdatedAt = now; entity.UpdatedByAccountId = current is null ? null : actor;
        if (entity.AuthType == EmailAuthType.NONE)
        {
            entity.Username = null; entity.CredentialCiphertext = null; entity.CredentialKeyVersion = null;
        }
        else if (!string.IsNullOrEmpty(request.Credential))
        {
            var protectedValue = cipher.Protect(request.Credential, entity.EmailConfigurationId);
            entity.CredentialCiphertext = protectedValue.Ciphertext; entity.CredentialKeyVersion = protectedValue.KeyVersion;
        }
        AdminValidation.Configuration(entity);
        if (entity.Status == CatalogStatus.ACTIVE && provider.Status != CatalogStatus.ACTIVE)
            throw new AdminFault(400, "EMAIL_PROVIDER_INVALID");
        if (current is null) db.EmailConfigurations.Add(entity);
        await Save(ct); await tx.CommitAsync(ct);
        return await View(entity, ct);
    }
    public async Task<EmailConfigurationView> SetConfigurationActive(ConfigurationVersion request, Guid actor, bool active, CancellationToken ct)
    {
        await using var tx = await Lock(ct);
        var entity = await Current(ct) ?? throw new AdminFault(404, "EMAIL_CONFIGURATION_NOT_FOUND");
        if (request.Version != entity.Version) throw new AdminFault(409, "CONCURRENCY_CONFLICT");
        var provider = active ? await Provider(entity.NotificationProviderId, ct) : null;
        entity.Status = active ? CatalogStatus.ACTIVE : CatalogStatus.INACTIVE;
        entity.IsDefault = active; entity.UpdatedByAccountId = actor; entity.UpdatedAt = clock.GetUtcNow();
        if (active)
        {
            AdminValidation.Configuration(entity);
            // Activation enables only the global SMTP transport; connection testing remains explicit.
            provider!.Status = CatalogStatus.ACTIVE;
        }
        await Save(ct); await tx.CommitAsync(ct);
        return await View(entity, ct);
    }
    public async Task<ValidationView> ValidateConfiguration(CancellationToken ct)
    {
        var entity = await Current(ct);
        var errors = new List<string>();
        if (entity is null) errors.Add("EMAIL_CONFIGURATION_NOT_FOUND");
        else
        {
            try { AdminValidation.Configuration(entity); await Provider(entity.NotificationProviderId, ct); }
            catch (AdminFault error) { errors.Add(error.Code); }
        }
        if (errors.Count != 0) return new(false, false, "CONFIGURATION_INVALID", errors.ToArray());
        EmailTransportResult result;
        try { result = await transport.VerifyAsync(PostgresEmailDeliveryStore.Connection(entity!), ct); }
        catch (OperationCanceledException) { result = new(TransportCategory.Cancelled); }
        catch { result = new(TransportCategory.ProviderError); }
        return new(true, result.Success, result.Success ? "SMTP_VERIFIED" : result.Code, result.Success ? [] : [result.Code]);
    }
    public async Task<TemplateView[]> GetTemplates(CancellationToken ct)
    {
        var ids = await db.NotificationTemplates.AsNoTracking().Where(t => db.NotificationTemplateVersions.Any(v =>
            v.NotificationTemplateId == t.NotificationTemplateId && v.Channel == NotificationChannel.EMAIL))
            .OrderBy(t => t.Code).Select(t => t.NotificationTemplateId).ToArrayAsync(ct);
        var result = new List<TemplateView>();
        foreach (var id in ids) result.Add(await GetTemplate(id, ct));
        return result.ToArray();
    }
    public async Task<TemplateView> GetTemplate(Guid templateId, CancellationToken ct)
    {
        var template = await Template(templateId, ct);
        var versions = await db.NotificationTemplateVersions.AsNoTracking().Where(v => v.NotificationTemplateId == templateId &&
            v.Channel == NotificationChannel.EMAIL).OrderBy(v => v.Locale).ThenByDescending(v => v.VersionNo).ToArrayAsync(ct);
        var variables = TemplatePolicy.Variables(template.Code);
        return new(templateId, template.Code, template.Name, template.Status, variables.Allowed, variables.Required, versions.Select(VersionView).ToArray());
    }
    public async Task<TemplateVersionView> CreateTemplateVersion(Guid templateId, NewTemplateVersion request, CancellationToken ct)
    {
        await using var tx = await Lock(ct);
        var template = await Template(templateId, ct);
        TemplatePolicy.Validate(template.Code, request);
        var maximum = await db.NotificationTemplateVersions.Where(v => v.NotificationTemplateId == templateId &&
            v.Channel == NotificationChannel.EMAIL && v.Locale == request.Locale).MaxAsync(v => (int?)v.VersionNo, ct) ?? 0;
        if (maximum == int.MaxValue) throw new AdminFault(409, "CONCURRENCY_CONFLICT");
        var entity = new NotificationTemplateVersion { TemplateVersionId = Guid.NewGuid(), NotificationTemplateId = templateId,
            VersionNo = maximum + 1, Channel = NotificationChannel.EMAIL, Locale = request.Locale,
            SubjectTemplate = request.SubjectTemplate, BodyTemplate = request.BodyTemplate, CreatedAt = clock.GetUtcNow() };
        db.NotificationTemplateVersions.Add(entity);
        await Save(ct); await tx.CommitAsync(ct);
        return VersionView(entity);
    }
    public async Task<TemplateVersionView> SetTemplateVersionActive(Guid templateId, Guid versionId, ActivateTemplateVersion request, CancellationToken ct)
    {
        await using var tx = await Lock(ct);
        var template = await Template(templateId, ct);
        if (template.Status != CatalogStatus.ACTIVE) throw new AdminFault(400, "EMAIL_TEMPLATE_INVALID");
        var target = await db.NotificationTemplateVersions.SingleOrDefaultAsync(v => v.NotificationTemplateId == templateId &&
            v.TemplateVersionId == versionId && v.Channel == NotificationChannel.EMAIL, ct)
            ?? throw new AdminFault(404, "EMAIL_TEMPLATE_VERSION_NOT_FOUND");
        TemplatePolicy.Validate(template.Code, new(target.Locale, target.SubjectTemplate ?? "", target.BodyTemplate));
        var previous = await db.NotificationTemplateVersions.SingleOrDefaultAsync(v => v.NotificationTemplateId == templateId &&
            v.Channel == NotificationChannel.EMAIL && v.Locale == target.Locale && v.IsActive, ct);
        if (previous?.TemplateVersionId != request.ExpectedActiveVersionId) throw new AdminFault(409, "CONCURRENCY_CONFLICT");
        if (previous?.TemplateVersionId == versionId) return VersionView(target);
        if (previous is not null) { previous.IsActive = false; await Save(ct); }
        target.IsActive = true; target.ActivatedAt ??= clock.GetUtcNow();
        await Save(ct); await tx.CommitAsync(ct);
        return VersionView(target);
    }
    private Task<EmailConfiguration?> Current(CancellationToken ct) => db.EmailConfigurations.OrderByDescending(e => e.Status == CatalogStatus.ACTIVE)
        .ThenByDescending(e => e.UpdatedAt).ThenBy(e => e.EmailConfigurationId).FirstOrDefaultAsync(ct);
    private async Task<NotificationProvider> Provider(Guid id, CancellationToken ct) =>
        await db.NotificationProviders.SingleOrDefaultAsync(p => p.NotificationProviderId == id && p.NotificationProviderId == GlobalSmtp.ProviderId &&
            p.Channel == NotificationChannel.EMAIL &&
            (p.ProviderCode == GlobalSmtp.ProviderCode || p.ProviderCode == GlobalSmtp.LegacyProviderCode), ct)
        ?? throw new AdminFault(400, "EMAIL_PROVIDER_INVALID");
    private async Task<NotificationTemplate> Template(Guid id, CancellationToken ct) =>
        await db.NotificationTemplates.SingleOrDefaultAsync(t => t.NotificationTemplateId == id && db.NotificationTemplateVersions.Any(v =>
            v.NotificationTemplateId == id && v.Channel == NotificationChannel.EMAIL), ct)
        ?? throw new AdminFault(404, "EMAIL_TEMPLATE_NOT_FOUND");
    private async Task<EmailConfigurationView> View(EmailConfiguration e, CancellationToken ct)
    {
        var provider = await db.NotificationProviders.SingleAsync(p => p.NotificationProviderId == e.NotificationProviderId, ct);
        return new(e.EmailConfigurationId, e.NotificationProviderId, e.NotificationProviderId == GlobalSmtp.ProviderId ? GlobalSmtp.ProviderCode : provider.ProviderCode, e.SmtpHost, e.SmtpPort, e.SecurityMode, e.AuthType,
            e.Username, e.CredentialCiphertext is not null, e.FromEmail, e.FromDisplayName, e.ReplyToEmail, e.Status, e.IsDefault,
            e.Version, e.CreatedByAccountId, e.UpdatedByAccountId, e.CreatedAt, e.UpdatedAt);
    }
    private static TemplateVersionView VersionView(NotificationTemplateVersion e) => new(e.TemplateVersionId, e.VersionNo, e.Channel, e.Locale,
        e.SubjectTemplate, e.BodyTemplate, e.IsActive, e.CreatedAt, e.ActivatedAt);
    private async Task<IDbContextTransaction> Lock(CancellationToken ct)
    {
        var tx = await db.Database.BeginTransactionAsync(ct);
        try { await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732816, 1)", ct); return tx; }
        catch { await tx.DisposeAsync(); throw; }
    }
    private async Task Save(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new AdminFault(409, "CONCURRENCY_CONFLICT"); }
    }
}
