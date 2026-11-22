using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests.Fixtures;
[CollectionDefinition(Name)]
public sealed class TestCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PlatformTenantIntegrationTests";
}
