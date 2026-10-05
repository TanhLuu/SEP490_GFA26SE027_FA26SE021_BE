using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Integration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class IamOutboxDispatcher(
    IOutboxMessageRepository repository,
    IIamTenantAccessService iamTenantAccessService,
    TimeProvider timeProvider,
    IOptions<OutboxProcessorOptions> options,
    ILogger<IamOutboxDispatcher> logger,
    IOptions<IamGrpcOptions>? iamOptions = null) : IOutboxDispatcher
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly OutboxProcessorOptions _options = options.Value;

    public async Task<OutboxDispatchResult> DispatchDueAsync(CancellationToken cancellationToken)
    {
        var attempted = 0;
        var published = 0;
        var failed = 0;
        // BatchSize bounds the cycle, not a prefetched batch: only one lease waits on one IAM call.
        for (var index = 0; index < _options.BatchSize; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var messages = await repository.ClaimDueAsync(timeProvider.GetUtcNow(), 1, _options.MaxRetryCount,
                TimeSpan.FromSeconds(_options.LeaseSeconds), cancellationToken);
            if (messages.Count == 0) break;
            var message = messages[0];
            var token = message.ClaimToken ?? throw new InvalidOperationException("Claim returned no ownership token.");
            attempted++;
            IamDispatchFailure? failure = null;
            try
            {
                // A paused process must not begin a call with an already-expired lease.
                if (message.LeaseUntil <= timeProvider.GetUtcNow().AddSeconds(
                    (iamOptions?.Value.TimeoutSeconds ?? 10) + OutboxProcessorOptions.LeaseSafetyMarginSeconds)) continue;
                if (message.PayloadVersion != 1)
                    throw new InvalidOperationException($"Unsupported outbox payload version {message.PayloadVersion}.");
                var command = JsonSerializer.Deserialize<AssociationAdminAccessCommand>(message.Payload, SerializerOptions)
                    ?? throw new InvalidOperationException("Outbox payload is empty.");
                if (command.CommandId != message.EventId || command.AccountId == Guid.Empty || command.TenantId == Guid.Empty)
                    throw new InvalidOperationException("Outbox IAM command identifiers are invalid.");
                if (message.EventType == IntegrationEventTypes.AssociationAdminAccessPreparationRequested)
                    await iamTenantAccessService.PrepareAssociationAdminAccessAsync(command.CommandId, command.AccountId, command.TenantId, cancellationToken);
                else if (message.EventType == IntegrationEventTypes.AssociationAdminAccessActivationRequested)
                    await iamTenantAccessService.ActivateAssociationAdminAccessAsync(command.CommandId, command.AccountId, command.TenantId, cancellationToken);
                else
                    throw new InvalidOperationException($"Unsupported outbox event type '{message.EventType}'.");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) { failure = IamTenantAccessFailureClassifier.Classify(exception); }

            // Persistence failures propagate, leaving the lease recoverable; never classify them as IAM rejection.
            bool completed;
            if (failure is null)
            {
                completed = await repository.MarkPublishedAsync(message.EventId, token, timeProvider.GetUtcNow(), cancellationToken);
                if (completed) published++;
            }
            else
            {
                var diagnostic = $"{failure.ErrorCode}: {failure.SafeMessage}";
                completed = failure.Retryable
                    ? await repository.MarkFailedAsync(message.EventId, token, diagnostic, timeProvider.GetUtcNow(), CalculateRetryDelay(message.RetryCount), cancellationToken)
                    : await repository.MarkTerminalFailureAsync(message.EventId, token, diagnostic, cancellationToken);
                if (completed) failed++;
            }
            logger.LogInformation("Outbox command {EventId}: {Outcome}.", message.EventId,
                !completed ? "ClaimLost" : failure is null ? "Published" : failure.ErrorCode);
        }
        return new OutboxDispatchResult(attempted, published, failed);
    }

    private TimeSpan CalculateRetryDelay(int currentRetryCount)
    {
        var exponent = Math.Min(currentRetryCount, 20);
        var seconds = _options.BaseRetryDelaySeconds * Math.Pow(2, exponent);
        return TimeSpan.FromSeconds(Math.Min(seconds, _options.MaxRetryDelaySeconds));
    }
}
