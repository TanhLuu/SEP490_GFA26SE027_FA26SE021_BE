using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetMySupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries;

// FN-012-03 Track and complete activation
public sealed class GetMySupportRequestsTests
{

    [Fact, UnitCase("FN-012-03", "UTCID09", "N", Pre = "Account has no registrations", Input = "Own registration page through legacy-named query",
        Return = "Empty registration page; account forwarded", Exception = "None")]
    public async Task FN012_03_UTCID09_ForwardsAccountToExistingRegistrationContract()
    {
        var lists = new FakePlatformLists();

        var result = await new GetMySupportRequestsQueryHandler(lists).Handle(new(TestData.AccountId, 1, 10), default);

        Assert.Empty(result.Items);
        Assert.Equal(TestData.AccountId, Assert.Single(lists.RegistrationAccounts));
    }
}
