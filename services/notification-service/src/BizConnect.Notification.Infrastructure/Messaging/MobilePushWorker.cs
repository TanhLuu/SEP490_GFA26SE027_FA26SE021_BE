using BizConnect.Notification.Application.Features.MobilePush.Commands.DispatchMobilePush;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.Notification.Infrastructure.Messaging;

/// <summary>Sends due pushes on several lanes until none is left, so a notice to every member does not hold up the chat
/// messages queued behind it. Each lane claims its own job; the queue skips jobs another lane holds.</summary>
public sealed class MobilePushWorker(IServiceScopeFactory scopes, ILogger<MobilePushWorker> logger) : BackgroundService
{
    private const int Lanes = 5;
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan AfterFailure = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var pause = Poll;
            try
            {
                if (await DispatchAsync(ct)) await Task.WhenAll(Enumerable.Range(0, Lanes).Select(_ => DrainAsync(ct)));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch { logger.LogWarning("Android push cycle failed; durable delivery will retry."); pause = AfterFailure; }
            try { await Task.Delay(pause, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
        }
    }

    private async Task DrainAsync(CancellationToken ct)
    {
        while (await DispatchAsync(ct)) { }
    }

    private async Task<bool> DispatchAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DispatchMobilePushCommand(), ct);
    }
}
