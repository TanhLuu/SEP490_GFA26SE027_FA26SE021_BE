using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed class ArticleUploadCleanupWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ArticleUploadCleanupWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
                var cutoff = clock.GetUtcNow().AddDays(-1);
                await db.ArticleFiles.Where(x=>!x.Retained && x.CreatedAt < cutoff).ExecuteDeleteAsync(ct);
            }
            catch (OperationCanceledException) when(ct.IsCancellationRequested) { return; }
            catch { log.LogWarning("Unused article upload cleanup will retry on the next cycle."); }
            try { await Task.Delay(TimeSpan.FromHours(1),ct); } catch (OperationCanceledException) when(ct.IsCancellationRequested) { return; }
        }
    }
}
