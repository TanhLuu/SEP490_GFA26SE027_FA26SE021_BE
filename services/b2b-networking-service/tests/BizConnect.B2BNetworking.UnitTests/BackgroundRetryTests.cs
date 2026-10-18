using BizConnect.B2BNetworking.Infrastructure.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class BackgroundRetryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailingDependencyYieldsInsteadOfSpinningAndStopIsGraceful(bool lifecycle)
    {
        var scopes = new UnavailableScopes();
        using BackgroundService worker = lifecycle
            ? new B2BLifecycleWorker(scopes, NullLogger<B2BLifecycleWorker>.Instance)
            : new B2BNotificationWorker(scopes, NullLogger<B2BNotificationWorker>.Instance);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        // Run startup on a separate thread so even an accidental synchronous retry loop is bounded.
        await Task.Run(() => worker.StartAsync(deadline.Token)).WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(1, scopes.Calls);
        await worker.StopAsync(deadline.Token).WaitAsync(TimeSpan.FromSeconds(1));
        Assert.NotNull(worker.ExecuteTask);
        Assert.True(worker.ExecuteTask!.IsCompletedSuccessfully);
    }

    private sealed class UnavailableScopes : IServiceScopeFactory
    {
        public int Calls;
        public IServiceScope CreateScope()
        {
            Interlocked.Increment(ref Calls);
            throw new InvalidOperationException("Test dependency unavailable");
        }
    }
}
