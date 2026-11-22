using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests.Fixtures;
[CollectionDefinition(Name)]
public sealed class TestCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "B2BNetworkingIntegrationTests";
}
