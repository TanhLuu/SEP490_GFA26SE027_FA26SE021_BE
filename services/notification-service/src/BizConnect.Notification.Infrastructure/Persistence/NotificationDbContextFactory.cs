using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace BizConnect.Notification.Infrastructure.Persistence;

public sealed class NotificationDbContextFactory : IDesignTimeDbContextFactory<NotificationDbContext>
{
    public NotificationDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection for Notification EF tooling.");
        var parsed = new NpgsqlConnectionStringBuilder(connection);
        if (parsed.Database != "notification_db" || parsed.Username != "notification_user")
            throw new InvalidOperationException("Notification EF tooling requires notification_db/notification_user.");
        return new(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(connection).Options);
    }
}

/// <summary>Design-time factory for the association-schema migrations (separate history in each association schema).</summary>
public sealed class NotificationAssociationDbContextFactory : IDesignTimeDbContextFactory<NotificationAssociationDbContext>
{
    public NotificationAssociationDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection for Notification EF tooling.");
        var parsed = new NpgsqlConnectionStringBuilder(connection);
        if (parsed.Database != "notification_db" || parsed.Username != "notification_user")
            throw new InvalidOperationException("Notification EF tooling requires notification_db/notification_user.");
        return new(new DbContextOptionsBuilder<NotificationAssociationDbContext>().UseNpgsql(connection).Options);
    }
}
