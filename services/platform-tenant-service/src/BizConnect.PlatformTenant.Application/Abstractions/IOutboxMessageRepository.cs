using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface IOutboxMessageRepository
{
    Task<IReadOnlyList<OutboxMessage>> ClaimDueAsync(
        DateTimeOffset now,
        int batchSize,
        int maxRetryCount,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken);

    Task<bool> MarkPublishedAsync(
        Guid eventId,
        Guid claimToken,
        DateTimeOffset publishedAt,
        CancellationToken cancellationToken);

    Task<bool> MarkFailedAsync(
        Guid eventId,
        Guid claimToken,
        string error,
        DateTimeOffset failedAt,
        TimeSpan retryDelay,
        CancellationToken cancellationToken);

    Task<bool> MarkTerminalFailureAsync(Guid eventId, Guid claimToken, string error, CancellationToken cancellationToken);
}
