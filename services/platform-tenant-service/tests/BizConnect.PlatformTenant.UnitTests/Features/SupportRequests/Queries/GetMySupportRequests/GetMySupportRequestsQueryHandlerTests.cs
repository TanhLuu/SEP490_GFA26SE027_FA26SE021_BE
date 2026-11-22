using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetMySupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetMySupportRequests;

public sealed class GetMySupportRequestsQueryHandlerTests
{

    [Fact]
    public async Task ForwardsAccountToExistingRegistrationContract()
    {
        var lists = new FakePlatformLists();

        var result = await new GetMySupportRequestsQueryHandler(lists).Handle(new(TestData.AccountId, 1, 10), default);

        Assert.Empty(result.Items);
        Assert.Equal(TestData.AccountId, Assert.Single(lists.RegistrationAccounts));
    }
}
