using Xunit;
namespace BizConnect.InsightsAudit.IntegrationTests.Fixtures;
[CollectionDefinition(Name)]
public sealed class TestCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "InsightsAuditIntegrationTests";
}
