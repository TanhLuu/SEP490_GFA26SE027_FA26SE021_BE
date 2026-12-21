using BizConnect.IntegrationTests;

namespace BizConnect.InsightsAudit.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture() : PostgresTestDatabase("insights_audit_db", disableTriggersOnReset: true) { }
