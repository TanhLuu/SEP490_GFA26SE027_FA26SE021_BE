using BizConnect.InsightsAudit.Domain;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class AuditIpTests
{
    [Fact]
    public void CanonicalizesRealIpAndPreservesMissingLegacyIp()
    {
        (string? Value, string? Expected)[] cases = [(null, null), ("", null),
            ("203.0.113.7", "203.0.113.7"), ("::ffff:203.0.113.7", "203.0.113.7"), ("2001:db8::42", "2001:db8::42")];
        Assert.Multiple(cases.Select(item => (Action)(() =>
            Assert.Equal(item.Expected, ReportingRules.NormalizeIpAddress(item.Value)))).ToArray());
    }

    [Fact]
    public void RejectsHeadersUrlsAndArbitraryText()
    {
        string[] values = ["198.51.100.4, 203.0.113.7", "https://203.0.113.7/", "not-an-ip"];
        Assert.Multiple(values.Select(value => (Action)(() =>
            Assert.Equal("INVALID_EVIDENCE", Assert.Throws<InsightsFailure>(() => ReportingRules.NormalizeIpAddress(value)).Code))).ToArray());
    }
}
