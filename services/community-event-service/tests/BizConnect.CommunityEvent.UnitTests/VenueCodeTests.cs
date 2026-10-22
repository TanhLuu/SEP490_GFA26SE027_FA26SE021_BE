using System.Security.Cryptography;
using BizConnect.CommunityEvent.Application.CheckIn;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class VenueCodeTests
{
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(32);
    private static readonly Guid Tenant = Guid.NewGuid(), Event = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 10, 13, 8, 0, 10, TimeSpan.Zero);

    [Fact]
    public void CodeIsAcceptedInItsWindowAndTheNextOneOnly()
    {
        var issued = VenueCodes.Issue(Key, Tenant, Event, Now);
        Assert.True(VenueCodes.Verify(Key, issued.Code, Tenant, Event, Now));
        Assert.True(VenueCodes.Verify(Key, issued.Code, Tenant, Event, Now.AddSeconds(VenueCodes.WindowSeconds)));
        Assert.False(VenueCodes.Verify(Key, issued.Code, Tenant, Event, Now.AddSeconds(2 * VenueCodes.WindowSeconds)));
        Assert.False(VenueCodes.Verify(Key, issued.Code, Tenant, Event, Now.AddSeconds(-VenueCodes.WindowSeconds)));
        Assert.Equal(20, issued.RefreshAfterSeconds);
        Assert.Equal(Now.AddSeconds(50), issued.ExpiresAt);
    }

    [Fact]
    public void ForeignEventTenantKeyOrTamperedSignatureIsRejected()
    {
        var code = VenueCodes.Issue(Key, Tenant, Event, Now).Code;
        Assert.False(VenueCodes.Verify(Key, code, Tenant, Guid.NewGuid(), Now));
        Assert.False(VenueCodes.Verify(Key, code, Guid.NewGuid(), Event, Now));
        Assert.False(VenueCodes.Verify(RandomNumberGenerator.GetBytes(32), code, Tenant, Event, Now));
        var last = code[^1] == '0' ? '1' : '0';
        Assert.False(VenueCodes.Verify(Key, code[..^1] + last, Tenant, Event, Now));
    }

    [Fact]
    public void MalformedCodeIsABadRequest()
    {
        string?[] codes = [null, "", "ceci1.00", "cevq1.not-a-guid.x.1.ab"];
        Assert.Multiple(codes.Select(code => (Action)(() =>
            Assert.Throws<ArgumentException>(() => VenueCodes.Verify(Key, code, Tenant, Event, Now)))).ToArray());
    }

    [Fact]
    public void CodeIsNeverLoggedThroughToString()
    {
        Assert.DoesNotContain("cevq1", VenueCodes.Issue(Key, Tenant, Event, Now).ToString());
        Assert.DoesNotContain("secret", new VenueCheckInRequest("secret").ToString());
    }
}
