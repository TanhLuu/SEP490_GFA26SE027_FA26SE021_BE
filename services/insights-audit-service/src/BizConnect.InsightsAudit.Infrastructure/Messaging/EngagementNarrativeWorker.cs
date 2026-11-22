using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.RunEngagementNarrativeJob;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.InsightsAudit.Infrastructure.Messaging;

public sealed class EngagementNarrativeWorker(IServiceScopeFactory scopes, IConfiguration config, EngagementNarrativeWakeup wakeup,
    ILogger<EngagementNarrativeWorker> log) : BackgroundService
{
    private static readonly TimeSpan IdlePoll = TimeSpan.FromSeconds(1);

    protected override Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("AiNarrative:WorkerEnabled", true)) return Task.CompletedTask;
        // Each lane claims its own job (SKIP LOCKED), so one slow provider call never queues every other request.
        var lanes = Math.Clamp(config.GetValue("AiNarrative:WorkerConcurrency", 4), 1, 32);
        return Task.WhenAll(Enumerable.Range(0, lanes).Select(_ => LaneAsync(ct)));
    }

    private async Task LaneAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var queued = wakeup.Next;
                using var scope = scopes.CreateScope();
                var token = Guid.NewGuid();
                var job = await scope.ServiceProvider.GetRequiredService<IEngagementNarrativeJobs>().ClaimAsync(token, ct);
                if (job is null)
                {
                    // New work in this process starts at once; work queued on another host is found by the poll.
                    try { await queued.WaitAsync(IdlePoll, ct); } catch (TimeoutException) { }
                    continue;
                }
                using var lease = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var heartbeat = RenewAsync(job.JobId, token, lease);
                try { await scope.ServiceProvider.GetRequiredService<ISender>().Send(new RunEngagementNarrativeJobCommand(job, token), lease.Token); }
                finally
                {
                    await lease.CancelAsync();
                    try { await heartbeat; } catch (OperationCanceledException) when (lease.IsCancellationRequested) { }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch
            {
                // Never include provider responses, request summaries or credentials in logs.
                log.LogWarning("Engagement AI worker could not complete its cycle; leased jobs remain recoverable.");
                try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            }
        }
    }

    private async Task RenewAsync(Guid jobId, Guid token, CancellationTokenSource lease)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(lease.Token))
        {
            try
            {
                using var scope = scopes.CreateScope();
                if (await scope.ServiceProvider.GetRequiredService<IEngagementNarrativeJobs>().RenewAsync(jobId, token, lease.Token)) continue;
            }
            catch (OperationCanceledException) when (lease.IsCancellationRequested) { return; }
            catch { }
            await lease.CancelAsync(); return;
        }
    }
}
