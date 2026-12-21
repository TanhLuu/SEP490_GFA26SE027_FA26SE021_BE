using BizConnect.IntegrationTests;

namespace BizConnect.CommunityEvent.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture() : PostgresTestDatabase("community_event_db") { }
