using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.CheckIn;

namespace BizConnect.CommunityEvent.UnitTests.Features.CheckIn;

// FN-049-01 Display rotating venue QR code
public sealed class VenueCodesTests
{

    [Fact, UnitCase("FN-049-01", "UTCID03", "B", Pre = "Valid stored state", Input = "VenueCodes: expires After Two Windows",
        Return = "Expires After Two Windows", Exception = "None")]
    public void FN049_01_UTCID03_ExpiresAfterTwoWindows()
    {
        var key = new VenueKey().Key!;
        var id = Guid.NewGuid();
        var issued = VenueCodes.Issue(key, TestData.Tenant, id, TestData.Now);

        Assert.True(VenueCodes.Verify(key, issued.Code, TestData.Tenant, id, TestData.Now.AddSeconds(30)));
        Assert.False(VenueCodes.Verify(key, issued.Code, TestData.Tenant, id, issued.ExpiresAt));
    }

    [Fact, UnitCase("FN-049-01", "UTCID04", "A", Pre = "Valid stored state", Input = "VenueCodes: rejects Forged Signature",
        Return = "Rejects Forged Signature", Exception = "None")]
    public void FN049_01_UTCID04_RejectsForgedSignature()
    {
        var key = new VenueKey().Key!;
        var id = Guid.NewGuid();
        var issued = VenueCodes.Issue(key, TestData.Tenant, id, TestData.Now);
        var forged = issued.Code[..^1] + (issued.Code[^1] == '0' ? "1" : "0");

        Assert.False(VenueCodes.Verify(key, forged, TestData.Tenant, id, TestData.Now));
    }
}
