namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = TestData.Now;
    public override DateTimeOffset GetUtcNow() => Now;
}
