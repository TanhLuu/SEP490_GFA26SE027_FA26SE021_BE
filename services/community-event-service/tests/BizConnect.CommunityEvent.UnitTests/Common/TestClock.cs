namespace BizConnect.CommunityEvent.UnitTests.Common;
internal sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = TestData.Now;
    public override DateTimeOffset GetUtcNow() => Now;
}
