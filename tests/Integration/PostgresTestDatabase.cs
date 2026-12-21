using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace BizConnect.IntegrationTests;

public abstract class PostgresTestDatabase(string database, bool disableTriggersOnReset = false) : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase(database).WithUsername("postgres").WithPassword("integration-admin").Build();
    public string ConnectionString { get; private set; } = null!;

    public virtual async Task InitializeAsync()
    {
        await Container.StartAsync();
        await using var connection = new NpgsqlConnection(Container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($$"""
            CREATE EXTENSION IF NOT EXISTS vector;
            CREATE ROLE integration_app LOGIN PASSWORD 'integration-only' NOSUPERUSER NOBYPASSRLS;
            ALTER DATABASE {{new NpgsqlCommandBuilder().QuoteIdentifier(database)}} OWNER TO integration_app;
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
        await using var command = new NpgsqlCommand($$"""
            {{(disableTriggersOnReset ? "SET session_replication_role = replica;" : "")}}
            SELECT set_config('app.tenant_scope','system',false);
            DO $cleanup$ DECLARE item record; BEGIN
              FOR item IN SELECT nspname FROM pg_namespace WHERE left(nspname,2)='t_' LOOP
                EXECUTE format('DROP SCHEMA %I CASCADE',item.nspname);
              END LOOP;
              FOR item IN SELECT tablename FROM pg_tables WHERE schemaname='public' AND tablename<>'__EFMigrationsHistory' LOOP
                EXECUTE format('TRUNCATE TABLE public.%I CASCADE',item.tablename);
              END LOOP;
            END $cleanup$;
            {{(disableTriggersOnReset ? "SET session_replication_role = origin;" : "")}}
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    public virtual Task DisposeAsync() => Container.DisposeAsync().AsTask();
}
