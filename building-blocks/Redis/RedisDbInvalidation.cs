using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.Caching;

public sealed class RedisSaveInvalidation(RedisRuntime redis) : SaveChangesInterceptor
{
    // Integration plumbing rewritten by background workers every few seconds; cached read DTOs never come from it.
    private static readonly HashSet<string> Plumbing = new(StringComparer.Ordinal) { "OutboxMessage", "InboxMessage", "DeliveryAttempt" };
    private static readonly ConditionalWeakTable<DbContext, object> AffectsReads = new();
    private static readonly object Marker = new();

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Remember(data.Context);
        return base.SavingChangesAsync(data, result, ct);
    }
    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result)
    {
        Remember(data.Context);
        return base.SavingChanges(data, result);
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken ct = default)
    {
        // Explicit transactions are invalidated by the committed-transaction interceptor.
        if (ShouldInvalidate(data.Context, result)) await redis.InvalidateAsync(CancellationToken.None);
        return result;
    }
    public override int SavedChanges(SaveChangesCompletedEventData data, int result)
    {
        if (ShouldInvalidate(data.Context, result)) redis.MarkWritten();
        return result;
    }

    private static void Remember(DbContext? context)
    {
        if (context is null) return;
        var relevant = context.ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && !Plumbing.Contains(e.Metadata.ClrType.Name));
        if (relevant) AffectsReads.AddOrUpdate(context, Marker); else AffectsReads.Remove(context);
    }

    private static bool ShouldInvalidate(DbContext? context, int result) =>
        result > 0 && context is not null && context.Database.CurrentTransaction is null && AffectsReads.Remove(context);
}

/// <summary>Raw SQL and bulk updates inside a transaction are invisible to the change tracker, so every commit
/// still rotates the generation.</summary>
public sealed class RedisTransactionInvalidation(RedisRuntime redis) : DbTransactionInterceptor
{
    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData data, CancellationToken ct = default) =>
        redis.InvalidateAsync(CancellationToken.None);
    public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData data) => redis.MarkWritten();
}

public static class RedisDbInvalidation
{
    public static DbContextOptionsBuilder WithRedisInvalidation(this DbContextOptionsBuilder options, IServiceProvider services)
    {
        if (services.GetService<RedisRuntime>() is { } redis)
            options.AddInterceptors(new RedisSaveInvalidation(redis), new RedisTransactionInvalidation(redis));
        return options;
    }
}
