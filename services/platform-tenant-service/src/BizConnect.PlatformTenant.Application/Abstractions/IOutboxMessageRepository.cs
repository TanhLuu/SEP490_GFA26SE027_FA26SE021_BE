using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IOutboxMessageRepository
{
    Task<IReadOnlyList<OutboxMessage>> GetDueAsync(
        DateTimeOffset now,
        int batchSize,
        int maxRetryCount,
        CancellationToken cancellationToken);

    Task MarkPublishedAsync(
        Guid eventId,
        DateTimeOffset publishedAt,
        CancellationToken cancellationToken);

    Task MarkFailedAsync(
        Guid eventId,
        string error,
        DateTimeOffset failedAt,
        TimeSpan retryDelay,
        CancellationToken cancellationToken);
}
