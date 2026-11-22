namespace BizConnect.Caching;

/// <summary>Disposable data only. Callers perform live authorization before invoking the factory/cache.</summary>
public interface IReadCache
{
    Task<T> ReadAsync<T>(string scope, string feature, object identity, int defaultSeconds,
        Func<CancellationToken, Task<T>> source, CancellationToken ct);
}
