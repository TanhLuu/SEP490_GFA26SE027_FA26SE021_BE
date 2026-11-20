using BizConnect.IAM.Application.Features.Accounts.Queries.GetMyProfile;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Queries.GetMyProfile;

public sealed class GetMyProfileQueryHandlerTests
{
    private readonly IamHarness _h = new();

    private Task<AccountProfile> Get(Guid account) => new GetMyProfileQueryHandler(_h.Accounts, _h.AccountActions()).Handle(new(account), default);

    [Fact]
    public async Task SelfRegisteredIsBusinessOwner()
    {
        var account = _h.Accounts.Seed();

        var profile = await Get(account.AccountId);

        Assert.Equal(account.Email, profile.Email);
        Assert.Equal("BUSINESS_OWNER", profile.OnboardingRole);
    }
}
