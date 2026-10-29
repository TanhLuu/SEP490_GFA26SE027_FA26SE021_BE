using Microsoft.EntityFrameworkCore;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Report5;
namespace BizConnect.Notification.IntegrationTests;

public sealed class Report5Fixture : Report5Postgres<NotificationDbContext>
{
    public override NotificationDbContext Open() => new(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(ConnectionString).Options);
    public Report5Api Api() => new(ConnectionString, Report5Api.DirectoryFor("notification-service", "BizConnect.Notification.API"));
}
