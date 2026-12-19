using BizConnect.InsightsAudit.Infrastructure.External;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Infrastructure;

public sealed class CapabilityMemoTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);
    private readonly FixedClock _clock = new(T0);
    private int _reads;

    private Task<bool> Read(bool enabled = true) { _reads++; return Task.FromResult(enabled); }

    [Fact]
    public async Task OneTenantCapabilityIsAskedOnceForManyMembers()
    {
        var memo = new CapabilityMemo(_clock);
        var tenant = Guid.NewGuid();

        for (var member = 0; member < 300; member++)
            Assert.True(await memo.GetAsync(tenant, "SURVEYS", () => Read()));

        Assert.Equal(1, _reads);
    }

    [Fact]
    public async Task DecisionsAreAskedAgainAfterThePlatformValidity()
    {
        var memo = new CapabilityMemo(_clock);
        var tenant = Guid.NewGuid();
        await memo.GetAsync(tenant, "VOTING", () => Read());

        _clock.Now = T0 + CapabilityMemo.Reuse;
        await memo.GetAsync(tenant, "VOTING", () => Read());

        Assert.Equal(2, _reads);
    }

    [Fact]
    public async Task CodesAndTenantsAreKeptApart()
    {
        var memo = new CapabilityMemo(_clock);
        var tenant = Guid.NewGuid();

        Assert.True(await memo.GetAsync(tenant, "SURVEYS", () => Read(true)));
        Assert.False(await memo.GetAsync(tenant, "VOTING", () => Read(false)));
        Assert.True(await memo.GetAsync(Guid.NewGuid(), "VOTING", () => Read(true)));
        Assert.Equal(3, _reads);
    }

    [Fact]
    public async Task AFailedReadIsNotReused()
    {
        var memo = new CapabilityMemo(_clock);
        var tenant = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            memo.GetAsync(tenant, "B2B_NETWORKING", () => { _reads++; return Task.FromException<bool>(new InvalidOperationException()); }));
        Assert.True(await memo.GetAsync(tenant, "B2B_NETWORKING", () => Read()));

        Assert.Equal(2, _reads);
    }
}
