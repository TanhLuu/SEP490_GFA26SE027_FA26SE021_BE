using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement.Commands.EvaluateEngagementFlags;
using BizConnect.InsightsAudit.Domain.Rules;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.InsightsAudit.Infrastructure.Messaging;

/// <summary>
/// Classifies every known association's members when the schedule Super Admin set (engagement_schedule_settings) is due.
/// The process-level switch EngagementFlags:Worker:Enabled only exists to keep tests and tools from running it.
/// </summary>
public sealed class EngagementFlagWorker(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock,
    ILogger<EngagementFlagWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("EngagementFlags:Worker:Enabled", true)) return;
        var poll = config.GetValue("EngagementFlags:Worker:PollSeconds", 300);
        if (poll is < 30 or > 3600) throw new InvalidOperationException("Invalid engagement classification poll interval.");
        var configured = (config.GetSection("OwnerSync:Schedule:TenantIds").Get<string[]>() ?? [])
            .Select(x => Guid.TryParse(x, out var id) ? id : Guid.Empty).Where(x => x != Guid.Empty).ToHashSet();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(poll));
        do
        {
            try
            {
                if (await DueAsync(ct)) await RunAsync(configured, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch { log.LogWarning("Engagement classification schedule could not be read; retry on next poll"); }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    private async Task<bool> DueAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        return EngagementScheduleRules.IsDue(await scope.ServiceProvider.GetRequiredService<IEngagementScheduleStore>().GetAsync(ct), clock.GetUtcNow());
    }

    private async Task RunAsync(HashSet<Guid> configured, CancellationToken ct)
    {
        var started = clock.GetUtcNow();
        HashSet<Guid> tenants = [.. configured];
        using (var scope = scopes.CreateScope())
            tenants.UnionWith(await scope.ServiceProvider.GetRequiredService<IEngagementFlagStore>().KnownTenantsAsync(ct));
        foreach (var tenant in tenants)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new EvaluateEngagementFlagsCommand(tenant), ct);
                log.LogInformation("Engagement classification {Tenant}: {Members} members, {Attention} need attention, {New} new, {Skipped} skipped",
                    tenant, result.Members, result.NeedsAttention, result.NewlyFlagged, result.Skipped);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (InsightsFailure failure)
            {
                // Package off, classifier/model unavailable or a source down: the association waits for the next run.
                log.LogInformation("Engagement classification skipped for {Tenant}: {Code}", tenant, failure.Code);
            }
            catch { log.LogWarning("Engagement classification failed for {Tenant}", tenant); }
        }
        using var mark = scopes.CreateScope();
        await mark.ServiceProvider.GetRequiredService<IEngagementScheduleStore>().MarkRunAsync(started, ct);
    }
}
