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
    ILogger<IamOutboxDispatcher> logger) : IOutboxDispatcher
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly OutboxProcessorOptions _options = options.Value;

    public async Task<OutboxDispatchResult> DispatchDueAsync(CancellationToken cancellationToken)
    {
        var messages = await repository.GetDueAsync(
            timeProvider.GetUtcNow(),
            _options.BatchSize,
            _options.MaxRetryCount,
            cancellationToken);
        var published = 0;
        var failed = 0;
        foreach (var message in messages)
        {
            try
            {
                if (message.PayloadVersion != 1)
                {
                    throw new InvalidOperationException(
                        $"Unsupported outbox payload version {message.PayloadVersion}.");
                }

                var command = JsonSerializer.Deserialize<AssociationAdminAccessCommand>(
                    message.Payload,
                    SerializerOptions)
                    ?? throw new InvalidOperationException("Outbox payload is empty.");
                if (command.CommandId != message.EventId
                    || command.AccountId == Guid.Empty
                    || command.TenantId == Guid.Empty)
                {
                    throw new InvalidOperationException(
                        "Outbox IAM command identifiers are invalid.");
                }

                if (message.EventType
                    == IntegrationEventTypes.AssociationAdminAccessPreparationRequested)
                {
                    await iamTenantAccessService.PrepareAssociationAdminAccessAsync(
                        command.CommandId,
                        command.AccountId,
                        command.TenantId,
                        cancellationToken);
                }
                else if (message.EventType
                    == IntegrationEventTypes.AssociationAdminAccessActivationRequested)
                {
                    await iamTenantAccessService.ActivateAssociationAdminAccessAsync(
                        command.CommandId,
                        command.AccountId,
                        command.TenantId,
                        cancellationToken);
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Unsupported outbox event type '{message.EventType}'.");
                }

                await repository.MarkPublishedAsync(
                    message.EventId,
                    timeProvider.GetUtcNow(),
                    cancellationToken);
                published++;
                logger.LogInformation(
                    "Published outbox IAM command {EventId} of type {EventType}.",
                    message.EventId,
                    message.EventType);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                failed++;
                var retryDelay = CalculateRetryDelay(message.RetryCount);
                await repository.MarkFailedAsync(
                    message.EventId,
                    exception.Message,
                    timeProvider.GetUtcNow(),
                    retryDelay,
                    cancellationToken);
                logger.LogWarning(
                    exception,
                    "Outbox IAM command {EventId} failed; next retry in {RetryDelay}.",
                    message.EventId,
                    retryDelay);
            }
        }

        return new OutboxDispatchResult(messages.Count, published, failed);
    }

    private TimeSpan CalculateRetryDelay(int currentRetryCount)
    {
        var exponent = Math.Min(currentRetryCount, 20);
        var seconds = _options.BaseRetryDelaySeconds * Math.Pow(2, exponent);
        return TimeSpan.FromSeconds(Math.Min(seconds, _options.MaxRetryDelaySeconds));
    }
}
