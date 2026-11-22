using Testcontainers.PostgreSql;
using Npgsql;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    public string ApplicationConnectionString { get; private set; } = null!;

    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder("pgvector/pgvector:pg18")
        .WithDatabase("billing_payment_test")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public async Task InitializeAsync()
    {
        await Container.StartAsync();
        await using var admin = new NpgsqlConnection(Container.GetConnectionString());
        await admin.OpenAsync();
        await using var command = new NpgsqlCommand("""
            CREATE ROLE billing_test_app LOGIN PASSWORD 'integration-only' NOSUPERUSER NOBYPASSRLS;
            ALTER DATABASE billing_payment_test OWNER TO billing_test_app;
            """, admin);
        await command.ExecuteNonQueryAsync();
        ApplicationConnectionString = new NpgsqlConnectionStringBuilder(Container.GetConnectionString())
        {
            Username = "billing_test_app",
            Password = "integration-only"
        }.ConnectionString;
    }

    public async Task DisposeAsync()
    {
        await Container.DisposeAsync();
    }
}
