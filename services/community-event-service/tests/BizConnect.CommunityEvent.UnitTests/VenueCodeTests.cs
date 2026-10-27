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

}
