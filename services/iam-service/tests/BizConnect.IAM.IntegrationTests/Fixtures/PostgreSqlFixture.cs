using BizConnect.IntegrationTests;

namespace BizConnect.IAM.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture() : PostgresTestDatabase("iam_db") { }
