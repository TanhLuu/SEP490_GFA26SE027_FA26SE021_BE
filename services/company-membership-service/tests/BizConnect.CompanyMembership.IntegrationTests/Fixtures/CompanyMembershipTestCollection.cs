using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests.Fixtures;

[CollectionDefinition(Name)]
public sealed class CompanyMembershipTestCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "CompanyMembershipIntegrationTests";
}
