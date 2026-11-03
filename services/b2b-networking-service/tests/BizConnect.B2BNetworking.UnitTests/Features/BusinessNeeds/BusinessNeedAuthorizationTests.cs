using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds;

public sealed class BusinessNeedAuthorizationTests
{
    // FN-033-01 Compose and edit BUY/SELL posts
    [Fact, UnitCase("FN-033-01", "UTCID06", "A", Pre = "Caller is a Super Admin", Input = "post on behalf of company C1", Return = "Refused",
        Exception = "RequestFailure 403 BUSINESS_NEED_OWNER_REQUIRED")]
    public void FN033_01_UTCID06_OnlyTheOwnerPosts() =>
        Assert.Equal("BUSINESS_NEED_OWNER_REQUIRED", Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(TestActor.SuperAdmin(), Guid.NewGuid())).Code);
}
