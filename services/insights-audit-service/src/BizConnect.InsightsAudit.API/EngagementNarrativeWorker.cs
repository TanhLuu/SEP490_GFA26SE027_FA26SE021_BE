using BizConnect.InsightsAudit.Application;

namespace BizConnect.InsightsAudit.API;

public sealed class EngagementNarrativeWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<EngagementNarrativeWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("AiNarrative:WorkerEnabled", true)) return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var token = Guid.NewGuid();
                var job = await scope.ServiceProvider.GetRequiredService<IEngagementNarrativeJobs>().ClaimAsync(token, ct);
                if (job is null) { await Task.Delay(TimeSpan.FromSeconds(1), ct); continue; }
                using var lease = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var heartbeat = RenewAsync(job.JobId, token, lease);
                try { await scope.ServiceProvider.GetRequiredService<EngagementNarrativeJobRunner>().RunAsync(job, token, lease.Token); }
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
