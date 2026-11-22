using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.Notification.Infrastructure.Persistence.Stores;

public sealed class EmailConfigurationStore(NotificationDbContext db) : IEmailConfigurationStore
{
    public Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => AdministrationLock.RunAsync(db, work, ct);

    public Task<EmailConfiguration?> CurrentAsync(CancellationToken ct) => db.EmailConfigurations
        .OrderByDescending(e => e.Status == CatalogStatus.ACTIVE).ThenByDescending(e => e.UpdatedAt).ThenBy(e => e.EmailConfigurationId)
        .FirstOrDefaultAsync(ct);

    public void Add(EmailConfiguration configuration) => db.EmailConfigurations.Add(configuration);

    public Task SaveAsync(CancellationToken ct) => AdministrationLock.SaveAsync(db, ct);
}
