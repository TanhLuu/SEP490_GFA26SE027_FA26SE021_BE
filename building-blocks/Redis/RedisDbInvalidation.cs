using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.Caching;

public sealed class RedisSaveInvalidation(RedisRuntime redis) : SaveChangesInterceptor
{
    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken ct = default)
    {
        // Explicit transactions are invalidated by the committed-transaction interceptor.
        if (result > 0 && data.Context?.Database.CurrentTransaction is null) await redis.InvalidateAsync(CancellationToken.None);
        return result;
    }
    public override int SavedChanges(SaveChangesCompletedEventData data, int result)
    {
        if (result > 0 && data.Context?.Database.CurrentTransaction is null) redis.InvalidateAsync().GetAwaiter().GetResult();
        return result;
    }
}

public sealed class RedisTransactionInvalidation(RedisRuntime redis) : DbTransactionInterceptor
{
    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData data, CancellationToken ct = default) =>
        redis.InvalidateAsync(CancellationToken.None);
    public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData data) => redis.InvalidateAsync().GetAwaiter().GetResult();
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
