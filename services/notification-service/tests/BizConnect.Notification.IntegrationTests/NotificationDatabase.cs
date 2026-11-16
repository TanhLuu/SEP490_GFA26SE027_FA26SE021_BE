using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Notification.Infrastructure.Persistence.Seeding;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.Notification.IntegrationTests;

/// <summary>Disposable notification database with the system email templates seeded.</summary>
public sealed class NotificationDatabase : IsolatedDatabase<NotificationDbContext>
{
    protected override Task SeedAsync(NotificationDbContext context) => new NotificationSeedService(context, TimeProvider.System).SeedAsync();
    public override NotificationDbContext Open() => new(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(ConnectionString).Options);
    public ServiceHost Api(bool seedAtStartup = false) => new(ConnectionString, ServiceHost.DirectoryFor("notification-service", "BizConnect.Notification.API"),
        seedStartup: seedAtStartup ? typeof(NotificationSeedStartup) : null);
}
