using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests.Fixtures;

[CollectionDefinition(Name)]
public sealed class BillingPaymentTestCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "BillingPaymentIntegrationTests";
}
