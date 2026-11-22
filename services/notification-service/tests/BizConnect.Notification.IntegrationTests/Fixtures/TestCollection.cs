using Xunit;
namespace BizConnect.Notification.IntegrationTests.Fixtures;
[CollectionDefinition(Name)]
public sealed class TestCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "NotificationIntegrationTests";
}
