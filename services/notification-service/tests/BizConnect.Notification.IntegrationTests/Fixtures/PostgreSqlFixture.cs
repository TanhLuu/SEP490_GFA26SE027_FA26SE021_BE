using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace BizConnect.Notification.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase("notification_db").WithUsername("postgres").WithPassword("integration-admin").Build();
    public string ConnectionString { get; private set; } = null!;
    public RabbitMqContainer Broker { get; } = new RabbitMqBuilder("rabbitmq:4.3.4-management")
        .WithUsername("notification-integration").WithPassword("integration-only").Build();

    public async Task InitializeAsync()
    {
        await Container.StartAsync();
        await Broker.StartAsync();
        foreach (var user in new[] { "company-integration", "community-integration" })
        {
            var added = await Broker.ExecAsync(["rabbitmqctl", "add_user", user, "integration-only"]);
            if (added.ExitCode != 0) throw new InvalidOperationException("Cannot create isolated broker publisher.");
            var permissions = await Broker.ExecAsync(["rabbitmqctl", "set_permissions", "-p", "/", user, ".*", ".*", ".*"]);
            if (permissions.ExitCode != 0) throw new InvalidOperationException("Cannot grant isolated broker publisher permissions.");
        }
        await using var connection = new NpgsqlConnection(Container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            CREATE EXTENSION IF NOT EXISTS vector;
            CREATE ROLE integration_app LOGIN PASSWORD 'integration-only' NOSUPERUSER NOBYPASSRLS;
            ALTER DATABASE notification_db OWNER TO integration_app;
            """, connection);
        await command.ExecuteNonQueryAsync();
        ConnectionString = new NpgsqlConnectionStringBuilder(Container.GetConnectionString())
        { Username = "integration_app", Password = "integration-only" }.ConnectionString;
    }

    public async Task ResetAsync()
    {
        // This connection is always obtained from this fixture's disposable container.
        await using var connection = new NpgsqlConnection(Container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT set_config('app.tenant_scope','system',false);
            DO $cleanup$ DECLARE item record; BEGIN
              FOR item IN SELECT nspname FROM pg_namespace WHERE left(nspname,2)='t_' LOOP
                EXECUTE format('DROP SCHEMA %I CASCADE',item.nspname);
              END LOOP;
              FOR item IN SELECT tablename FROM pg_tables WHERE schemaname='public' AND tablename<>'__EFMigrationsHistory' LOOP
                EXECUTE format('TRUNCATE TABLE public.%I CASCADE',item.tablename);
              END LOOP;
            END $cleanup$;
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync() { await Broker.DisposeAsync(); await Container.DisposeAsync(); }
}
