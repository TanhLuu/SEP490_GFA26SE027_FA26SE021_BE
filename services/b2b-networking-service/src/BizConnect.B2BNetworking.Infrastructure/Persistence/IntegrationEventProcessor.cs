using System.Data;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

public sealed class IntegrationEventProcessor(B2BNetworkingDbContext db, IClock clock,
    ILogger<IntegrationEventProcessor> logger) : IIntegrationEventProcessor
{
    public async Task<ProjectionResult> ProcessAsync(IntegrationEnvelope envelope,
        Func<CancellationToken, Task> mutation, CancellationToken cancellationToken)
    {
        if (db.ChangeTracker.HasChanges() || db.Database.CurrentTransaction is not null)
            throw new RequestFailure(409, "INTEGRATION_UNIT_OF_WORK_REQUIRED");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            try
            {
                if (await db.Inbox.AsNoTracking().AnyAsync(x => x.EventId == envelope.EventId, cancellationToken))
                    return ProjectionResult.Duplicate;
                var message = new InboxMessage
                {
                    EventId = envelope.EventId,
                    EventType = envelope.EventType,
                    ProducerService = envelope.ProducerService,
                    AggregateType = envelope.AggregateType,
                    AggregateId = envelope.AggregateId,
                    PayloadVersion = envelope.PayloadVersion,
                    Payload = envelope.Payload,
                    OccurredAt = envelope.OccurredAt,
                    ReceivedAt = clock.UtcNow
                };
                db.Inbox.Add(message);
                await db.SaveChangesAsync(cancellationToken);
                await mutation(cancellationToken);
                message.Status = "PROCESSED";
                message.ProcessedAt = clock.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                logger.LogInformation("Projection event {EventId} processed ({EventType})", envelope.EventId, envelope.EventType);
                return ProjectionResult.Processed;
            }
            catch (Exception exception) when (Retryable(exception))
            {
                await PostgresFailure.RollbackIfActiveAsync(transaction, cancellationToken);
                await transaction.DisposeAsync();
                db.ChangeTracker.Clear();
                if (await db.Inbox.AsNoTracking().AnyAsync(x => x.EventId == envelope.EventId, cancellationToken))
                    return ProjectionResult.Duplicate;
                logger.LogWarning("Projection event {EventId} retry {Attempt}", envelope.EventId, attempt + 1);
                if (attempt == 2) throw new RequestFailure(409, "PROJECTION_CONCURRENCY_CONFLICT");
            }
            catch
            {
                await PostgresFailure.RollbackIfActiveAsync(transaction, cancellationToken);
                db.ChangeTracker.Clear();
                throw;
            }
        }
        throw new RequestFailure(409, "PROJECTION_CONCURRENCY_CONFLICT");
    }
    private static bool Retryable(Exception exception)
    {
        var postgres = PostgresFailure.Find(exception);
        return postgres?.SqlState is PostgresErrorCodes.SerializationFailure
            or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation;
    }
}
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
