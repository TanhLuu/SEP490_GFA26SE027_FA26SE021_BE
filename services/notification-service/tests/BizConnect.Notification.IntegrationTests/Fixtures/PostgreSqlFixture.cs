using Testcontainers.RabbitMq;
using BizConnect.IntegrationTests;

namespace BizConnect.Notification.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture() : PostgresTestDatabase("notification_db")
{
    public RabbitMqContainer Broker { get; } = new RabbitMqBuilder("rabbitmq:4.3.4-management")
        .WithUsername("notification-integration").WithPassword("integration-only").Build();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await Broker.StartAsync();
        foreach (var user in new[] { "company-integration", "community-integration" })
        {
            var added = await Broker.ExecAsync(["rabbitmqctl", "add_user", user, "integration-only"]);
            if (added.ExitCode != 0) throw new InvalidOperationException("Cannot create isolated broker publisher.");
            var permissions = await Broker.ExecAsync(["rabbitmqctl", "set_permissions", "-p", "/", user, ".*", ".*", ".*"]);
            if (permissions.ExitCode != 0) throw new InvalidOperationException("Cannot grant isolated broker publisher permissions.");
        }
    }

    public override async Task DisposeAsync()
    {
        try { await Broker.DisposeAsync(); }
        finally { await base.DisposeAsync(); }
    }
}
