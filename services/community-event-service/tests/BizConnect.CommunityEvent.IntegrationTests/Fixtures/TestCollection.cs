using Xunit;
namespace BizConnect.CommunityEvent.IntegrationTests.Fixtures;
[CollectionDefinition(Name)]
public sealed class TestCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "CommunityEventIntegrationTests";
}
