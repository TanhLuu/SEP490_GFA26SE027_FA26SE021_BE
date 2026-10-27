using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed class ArticleUploadCleanupWorker(IServiceScopeFactory scopes, TimeProvider clock, TenantWorkScopes tenants,
    ILogger<ArticleUploadCleanupWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await tenants.ForEachAsync(async _ =>
                {
                    using var scope = scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
                    var cutoff = clock.GetUtcNow().AddDays(-1);
                    await scope.ServiceProvider.GetRequiredService<BizConnect.CommunityEvent.Application.Content.IArticleWorkspaceStore>().CleanupFilesAsync(cutoff,ct);
                }, () => log.LogWarning("Unused article upload cleanup failed for one association; it will retry on the next cycle."), ct);
            }
            catch (OperationCanceledException) when(ct.IsCancellationRequested) { return; }
            catch { log.LogWarning("Unused article upload cleanup will retry on the next cycle."); }
            try { await Task.Delay(TimeSpan.FromHours(1),ct); } catch (OperationCanceledException) when(ct.IsCancellationRequested) { return; }
        }
    }
}
