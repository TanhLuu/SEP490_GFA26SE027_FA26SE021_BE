using BizConnect.InsightsAudit.Domain;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class AuditIpTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8::42", "2001:db8::42")]
    public void CanonicalizesRealIpAndPreservesMissingLegacyIp(string? value, string? expected)
        => Assert.Equal(expected, ReportingRules.NormalizeIpAddress(value));

    [Theory]
    [InlineData("198.51.100.4, 203.0.113.7")]
    [InlineData("https://203.0.113.7/")]
    [InlineData("not-an-ip")]
    public void RejectsHeadersUrlsAndArbitraryText(string value)
        => Assert.Equal("INVALID_EVIDENCE", Assert.Throws<InsightsFailure>(() => ReportingRules.NormalizeIpAddress(value)).Code);
}
