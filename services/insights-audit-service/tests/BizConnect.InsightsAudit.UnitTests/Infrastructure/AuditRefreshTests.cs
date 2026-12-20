using BizConnect.InsightsAudit.Infrastructure.External;
using BizConnect.InsightsAudit.UnitTests.Common;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests.Infrastructure;

public sealed class AuditRefreshTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);
    private readonly FixedClock _clock = new(T0);
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();
    private readonly Dictionary<Guid, TaskCompletionSource<string>> _gates = [];
    private readonly List<(string Producer, Guid? Tenant)> _calls = [];

    private AuditRefresh Create() => new(_clock, (producer, tenant) =>
    {
        lock (_calls) _calls.Add((producer, tenant));
        return tenant is { } id && _gates.TryGetValue(id, out var gate) ? gate.Task : Task.FromResult("UPDATED");
    });

    private int CallsFor(Guid tenant) { lock (_calls) return _calls.Count(x => x.Tenant == tenant); }

    [Fact]
    public async Task AFreshScopeIsAnsweredWhileAnotherAssociationIsStillRefreshing()
    {
        var refresh = Create();
        Assert.Equal("UPDATED", (await refresh.RefreshAsync(_tenantB, default)).Status);
        _gates[_tenantA] = new(TaskCreationOptions.RunContinuationsAsynchronously);

        var slow = refresh.RefreshAsync(_tenantA, default);
        var fresh = refresh.RefreshAsync(_tenantB, default);

        Assert.True(fresh.IsCompletedSuccessfully);
        Assert.False(slow.IsCompleted);
        _gates[_tenantA].SetResult("UPDATED");
        Assert.Equal("UPDATED", (await slow.WaitAsync(Wait)).Status);
    }

    [Fact]
    public async Task AssociationsRefreshIndependently()
    {
        var refresh = Create();
        _gates[_tenantA] = new(TaskCreationOptions.RunContinuationsAsynchronously);

        var slow = refresh.RefreshAsync(_tenantA, default);
        var other = await refresh.RefreshAsync(_tenantB, default).WaitAsync(Wait);

        Assert.Equal("UPDATED", other.Status);
        Assert.False(slow.IsCompleted);
        _gates[_tenantA].SetResult("UNAVAILABLE");
        Assert.Equal("UNAVAILABLE", (await slow.WaitAsync(Wait)).Status);
    }

    [Fact]
    public async Task ConcurrentSearchesOfOneAssociationShareOneRefresh()
    {
        var refresh = Create();
        _gates[_tenantA] = new(TaskCreationOptions.RunContinuationsAsynchronously);

        var searches = Enumerable.Range(0, 20).Select(_ => refresh.RefreshAsync(_tenantA, default)).ToArray();
        _gates[_tenantA].SetResult("UPDATED");
        await Task.WhenAll(searches).WaitAsync(Wait);

        Assert.Equal(OwnerProjectionSync.Channels.Count, CallsFor(_tenantA));
    }

    [Fact]
    public async Task AResultIsReusedForOneMinuteThenRefreshedAgain()
    {
        var refresh = Create();
        await refresh.RefreshAsync(_tenantA, default);
        _clock.Now = T0 + AuditRefresh.Freshness - TimeSpan.FromSeconds(1);
        await refresh.RefreshAsync(_tenantA, default);
        Assert.Equal(OwnerProjectionSync.Channels.Count, CallsFor(_tenantA));

        _clock.Now = T0 + AuditRefresh.Freshness;
        await refresh.RefreshAsync(_tenantA, default);
        Assert.Equal(2 * OwnerProjectionSync.Channels.Count, CallsFor(_tenantA));
    }

    [Fact]
    public async Task ASearchThatGivesUpDoesNotCancelTheRefreshForOthers()
    {
        var refresh = Create();
        _gates[_tenantA] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using var leaving = new CancellationTokenSource();

        var abandoned = refresh.RefreshAsync(_tenantA, leaving.Token);
        var staying = refresh.RefreshAsync(_tenantA, default);
        leaving.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);

        _gates[_tenantA].SetResult("UPDATED");
        Assert.Equal("UPDATED", (await staying.WaitAsync(Wait)).Status);
        Assert.Equal(OwnerProjectionSync.Channels.Count, CallsFor(_tenantA));
    }

    [Fact]
    public async Task AFailedRefreshKeepsTheLastSuccessfulTime()
    {
        var refresh = Create();
        await refresh.RefreshAsync(_tenantA, default);
        _clock.Now = T0 + AuditRefresh.Freshness;
        _gates[_tenantA] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _gates[_tenantA].SetResult("UNAVAILABLE");

        var failed = await refresh.RefreshAsync(_tenantA, default);

        Assert.Equal("UNAVAILABLE", failed.Status);
        Assert.Equal(T0, failed.LastSynchronizedAt);
    }
}
