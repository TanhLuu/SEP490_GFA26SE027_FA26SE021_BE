using Npgsql;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class PostgreSqlTestDatabaseGuardTests
{
    [Theory]
    [InlineData("platform_tenant_db")]
    [InlineData("billing_payment_db")]
    [InlineData("postgres")]
    [InlineData("")]
    public void RefusesNonTestDatabasesBeforeAnyConnectionIsOpened(string database)
    {
        var connection = new NpgsqlConnectionStringBuilder { Host = "localhost", Database = database, Username = "fixture" };
        Assert.Throws<InvalidOperationException>(() => PostgreSqlTestDatabase.ValidatedConnection(connection.ConnectionString));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void MissingConfigurationIsNotAcceptedAsAnIntegrationPass(string? connection) =>
        Assert.Throws<InvalidOperationException>(() => PostgreSqlTestDatabase.ValidatedConnection(connection));

    [Fact]
    public void TestConnectionsDoNotKeepCallerSearchPathPoolingOrSensitiveErrorDetails()
    {
        var input = new NpgsqlConnectionStringBuilder {
            Host = "localhost", Database = "platform_tenant_db_test", Username = "fixture",
            SearchPath = "untrusted_schema", Pooling = true, IncludeErrorDetail = true
        };
        var result = new NpgsqlConnectionStringBuilder(PostgreSqlTestDatabase.ValidatedConnection(input.ConnectionString));
        Assert.Equal("platform_tenant_db_test", result.Database);
        Assert.Equal("public", result.SearchPath);
        Assert.False(result.Pooling);
        Assert.False(result.IncludeErrorDetail);
    }
}
