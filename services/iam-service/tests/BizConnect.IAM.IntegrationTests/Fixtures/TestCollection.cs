using Xunit;
namespace BizConnect.IAM.IntegrationTests.Fixtures;
[CollectionDefinition(Name)]
public sealed class TestCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "IAMIntegrationTests";
}
