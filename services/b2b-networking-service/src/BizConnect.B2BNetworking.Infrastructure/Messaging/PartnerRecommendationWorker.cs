using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RefreshRecommendation;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.SweepRecommendations;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.B2BNetworking.Infrastructure.Messaging;

/// <summary>
/// Keeps stored partner recommendations current: periodically pulls the Company directory projection,
/// sweeps for new/changed subjects and members, then recomputes due lists one per DI scope.
/// </summary>
public sealed class PartnerRecommendationWorker(IServiceScopeFactory scopes, RecommendationRefreshOptions options,
    ILogger<PartnerRecommendationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextSweep = DateTimeOffset.MinValue;
        var nextDirectory = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = DateTimeOffset.UtcNow;
                if (now >= nextDirectory)
                {
                    nextDirectory = now.AddMinutes(options.DirectoryRefreshMinutes);
                    await RunAsync<ICompanyAuthority>((authority, ct) => authority.RefreshDirectoryAsync(null, ct), "directory refresh", stoppingToken);
                }
                if (now >= nextSweep)
                {
                    nextSweep = now.AddSeconds(options.SweepSeconds);
                    await RunAsync<ISender>(async (sender, ct) =>
                    {
                        var result = await sender.Send(new SweepRecommendationsCommand(), ct);
                        if (result.Created + result.MarkedDirty > 0)
                            logger.LogInformation("Recommendation sweep: {Created} new, {Dirty} changed lists", result.Created, result.MarkedDirty);
                    }, "sweep", stoppingToken);
                }
                await ProcessDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogWarning("Recommendation worker cycle failed ({Error})", error.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(options.PollSeconds), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task ProcessDueAsync(CancellationToken ct)
    {
        IReadOnlyList<RecommendationKey> due = [];
        await RunAsync<IRecommendationStore>(async (store, token) => due = await store.DueAsync(DateTimeOffset.UtcNow, options.BatchSize, token),
            "due lookup", ct);
        foreach (var key in due)
            await RunAsync<ISender>((sender, token) => sender.Send(new RefreshRecommendationCommand(key), token), "refresh", ct);
    }

    private async Task RunAsync<T>(Func<T, CancellationToken, Task> action, string step, CancellationToken ct) where T : notnull
    {
        try
        {
            using var scope = scopes.CreateScope();
            await action(scope.ServiceProvider.GetRequiredService<T>(), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        // Never log payloads, tokens or connection strings; the step and exception type are enough to diagnose.
        catch (Exception error) { logger.LogWarning("Recommendation {Step} failed ({Error})", step, error.GetType().Name); }
    }
}
