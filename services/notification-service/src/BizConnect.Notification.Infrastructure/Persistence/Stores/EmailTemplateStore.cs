using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.Notification.Infrastructure.Persistence.Stores;

public sealed class EmailTemplateStore(NotificationDbContext db) : IEmailTemplateStore
{
    public Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => AdministrationLock.RunAsync(db, work, ct);

    public async Task<IReadOnlyList<NotificationTemplate>> ListAsync(CancellationToken ct) =>
        await EmailTemplates().AsNoTracking().OrderBy(t => t.Code).ToArrayAsync(ct);

    public Task<NotificationTemplate?> FindAsync(Guid templateId, CancellationToken ct) =>
        EmailTemplates().SingleOrDefaultAsync(t => t.NotificationTemplateId == templateId, ct);

    public async Task<IReadOnlyList<NotificationTemplateVersion>> VersionsAsync(Guid templateId, CancellationToken ct) =>
        await EmailVersions(templateId).AsNoTracking().OrderByDescending(v => v.VersionNo).ToArrayAsync(ct);

    public Task<NotificationTemplateVersion?> FindVersionAsync(Guid templateId, Guid versionId, CancellationToken ct) =>
        EmailVersions(templateId).SingleOrDefaultAsync(v => v.TemplateVersionId == versionId, ct);

    public Task<NotificationTemplateVersion?> ActiveVersionAsync(Guid templateId, CancellationToken ct) =>
        EmailVersions(templateId).SingleOrDefaultAsync(v => v.IsActive, ct);

    public void AddVersion(NotificationTemplateVersion version) => db.NotificationTemplateVersions.Add(version);

    public Task SaveAsync(CancellationToken ct) => AdministrationLock.SaveAsync(db, ct);

    private IQueryable<NotificationTemplate> EmailTemplates() => db.NotificationTemplates.Where(t => db.NotificationTemplateVersions
        .Any(v => v.NotificationTemplateId == t.NotificationTemplateId && v.Channel == NotificationChannel.EMAIL));

    private IQueryable<NotificationTemplateVersion> EmailVersions(Guid templateId) => db.NotificationTemplateVersions
        .Where(v => v.NotificationTemplateId == templateId && v.Channel == NotificationChannel.EMAIL);
}
