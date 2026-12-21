using BizConnect.IntegrationTests;

namespace BizConnect.PlatformTenant.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture() : PostgresTestDatabase("platform_tenant_db", disableTriggersOnReset: true) { }
