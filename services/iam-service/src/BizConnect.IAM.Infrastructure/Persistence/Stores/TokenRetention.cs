using BizConnect.IAM.Application.Features.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.IAM.Infrastructure.Persistence.Stores;

public sealed record TokenRetentionResult(int RefreshTokens, int Sessions, int ActionTokens)
{
    public int Total => RefreshTokens + Sessions + ActionTokens;
}

/// <summary>Deletes dead refresh tokens, sessions and e-mail action tokens in bounded batches.</summary>
/// <remarks>Order matters: refresh tokens first (they reference their session and their parent token), then sessions that no
/// longer have any refresh token. A parent link from a newer token to a deleted one is cleared first; nothing reads that lineage.
/// Login and revocation history stays in the outbox/audit events, so reports are unaffected.</remarks>
public sealed class TokenRetentionService(IAMDbContext db, TokenRetentionOptions options, TimeProvider clock)
{
    public async Task<TokenRetentionResult> PurgeAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var refresh = await BatchesAsync(async () =>
        {
            var ids = await db.RefreshTokens.Where(TokenRetentionRules.DeletableRefreshToken(now, options))
                .OrderBy(x => x.ExpiresAt).Select(x => x.RefreshTokenId).Take(options.BatchSize).ToListAsync(ct);
            if (ids.Count == 0) return 0;
            // Joins a caller's transaction when there is one; otherwise unlinking and deleting commit together.
            await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;
            await db.RefreshTokens.Where(x => x.ParentTokenId != null && ids.Contains(x.ParentTokenId.Value))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ParentTokenId, (Guid?)null), ct);
            var deleted = await db.RefreshTokens.Where(x => ids.Contains(x.RefreshTokenId)).ExecuteDeleteAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return deleted;
        });
        var sessions = await BatchesAsync(async () =>
        {
            var ids = await db.Sessions.Where(TokenRetentionRules.EndedSession(now, options))
                .Where(s => !db.RefreshTokens.Any(t => t.SessionId == s.SessionId))
                .Select(x => x.SessionId).Take(options.BatchSize).ToListAsync(ct);
            return ids.Count == 0 ? 0 : await db.Sessions.Where(x => ids.Contains(x.SessionId)).ExecuteDeleteAsync(ct);
        });
        var actions = await BatchesAsync(async () =>
        {
            var ids = await db.AccountActionTokens.Where(TokenRetentionRules.DeletableActionToken(now, options))
                .Select(x => x.TokenId).Take(options.BatchSize).ToListAsync(ct);
            return ids.Count == 0 ? 0 : await db.AccountActionTokens.Where(x => ids.Contains(x.TokenId)).ExecuteDeleteAsync(ct);
        });
        return new(refresh, sessions, actions);
    }

    private async Task<int> BatchesAsync(Func<Task<int>> batch)
    {
        var total = 0;
        for (var i = 0; i < options.MaxBatchesPerRun; i++)
        {
            var deleted = await batch();
            total += deleted;
            if (deleted < options.BatchSize) break;
        }
        return total;
    }
}

/// <summary>Runs <see cref="TokenRetentionService"/> on a fixed interval; a failed run is retried at the next interval.</summary>
public sealed class TokenRetentionWorker(IServiceScopeFactory scopes, TokenRetentionOptions options, ILogger<TokenRetentionWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<TokenRetentionService>().PurgeAsync(stoppingToken);
                if (result.Total > 0)
                    logger.LogInformation("Token retention removed {RefreshTokens} refresh tokens, {Sessions} sessions and {ActionTokens} action tokens.",
                        result.RefreshTokens, result.Sessions, result.ActionTokens);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Token retention run failed; retrying at the next interval."); }
            try { await Task.Delay(options.Interval, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
