using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.CheckIn;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn;

// FN-049-01 Display the event check-in code
public sealed class VenueCodesTests
{

    [Fact, UnitCase("FN-049-01", "UTCID03", "B", Pre = "Venue code issued at T", Input = "Verify at T+30s and at its expiry time",
        Return = "Valid at T+30s; rejected at expiry (two 30-second windows)", Exception = "None")]
    public void FN049_01_UTCID03_ExpiresAfterTwoWindows()
    {
        var key = new VenueKey().Key!;
        var id = Guid.NewGuid();
        var issued = VenueCodes.Issue(key, TestData.Tenant, id, TestData.Now);

        Assert.True(VenueCodes.Verify(key, issued.Code, TestData.Tenant, id, TestData.Now.AddSeconds(30)));
        Assert.False(VenueCodes.Verify(key, issued.Code, TestData.Tenant, id, issued.ExpiresAt));
    }

}
