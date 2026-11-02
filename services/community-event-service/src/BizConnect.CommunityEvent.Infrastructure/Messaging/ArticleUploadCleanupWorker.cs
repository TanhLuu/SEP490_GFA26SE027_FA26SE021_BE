using BizConnect.CommunityEvent.Application.Features.Content.Commands.CleanupArticleUploads;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using BizConnect.Tenancy;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
public sealed class ArticleUploadCleanupWorker(IServiceScopeFactory scopes, TenantWorkScopes tenants, ILogger<ArticleUploadCleanupWorker> log) : BackgroundService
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
                    await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CommunityEvent.Application.Features.Content.Commands.CleanupArticleUploads.CleanupArticleUploadsCommand(), ct);
                }, () => log.LogWarning("Unused article upload cleanup failed for one association; it will retry on the next cycle."), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                log.LogWarning("Unused article upload cleanup will retry on the next cycle.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromHours(1), ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                return;
            }
        }
    }
}
