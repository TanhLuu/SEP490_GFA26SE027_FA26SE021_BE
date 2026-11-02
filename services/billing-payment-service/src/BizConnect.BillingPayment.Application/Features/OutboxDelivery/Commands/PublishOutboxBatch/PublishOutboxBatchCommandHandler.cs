using BizConnect.BillingPayment.Application.Common;
using System.Text.Json;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.OutboxDelivery.Commands.PublishOutboxBatch;
public sealed class PublishOutboxBatchCommandHandler(IOutboxStore store, IEventTransport transport, TimeProvider clock) : IRequestHandler<PublishOutboxBatchCommand, int>
{
    public async Task<int> Handle(PublishOutboxBatchCommand request, CancellationToken ct)
    {
        var batchSize = request.BatchSize;
        var retry = request.Retry;
        var timeoutSeconds = request.TimeoutSeconds;
        BillingActor.Require(batchSize is >= 1 and <= 100 && timeoutSeconds is >= 1 and <= 60, 400, "INVALID_OUTBOX_CONFIGURATION");
        retry.Validate();
        if (!transport.Configured)
            throw new BillingException(503, "BROKER_TRANSPORT_NOT_CONFIGURED");
        var attempted = 0;
        while (attempted < batchSize && await store.ProcessNextAsync(clock.GetUtcNow(), async (row, token) =>
        {
            IntegrationEnvelope envelope;
            try
            {
                envelope = IntegrationEnvelope.From(row);
                if (!DeliveryRules.SupportedOutbox(envelope.EventType, envelope.PayloadVersion))
                    throw new BillingException(400, "UNSUPPORTED_OUTBOX_CONTRACT");
            }
            catch (Exception e)when (e is JsonException or BillingException)
            {
                row.Status = OutboxStatus.FAILED;
                row.LastError = DeliveryRules.Failure("INVALID_OUTBOX_CONTRACT", null);
                return;
            }

            var code = "BROKER_UNAVAILABLE";
            PublishOutcome outcome;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                outcome = await transport.PublishAsync(envelope, timeout.Token).WaitAsync(timeout.Token);
            }
            catch (OperationCanceledException)when (!token.IsCancellationRequested)
            {
                outcome = PublishOutcome.Unavailable;
                code = "BROKER_TIMEOUT";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                outcome = PublishOutcome.Unavailable;
            } // Never retain/log provider exception text.

            if (outcome == PublishOutcome.Acknowledged)
            {
                row.Status = OutboxStatus.PUBLISHED;
                row.PublishedAt = clock.GetUtcNow();
                row.LastError = null;
                return;
            }

            row.RetryCount++;
            if (outcome == PublishOutcome.Rejected)
                code = "BROKER_REJECTED";
            row.Status = row.RetryCount >= retry.MaxAttempts ? OutboxStatus.FAILED : OutboxStatus.PENDING;
            row.LastError = DeliveryRules.Failure(code, row.Status == OutboxStatus.PENDING ? retry.Next(clock.GetUtcNow(), row.RetryCount) : null);
        // Crash after broker acknowledgement but before DB commit can replay the same eventId:
        // this port is at-least-once; consumers must deduplicate, not promise distributed exactly-once.
        }, ct))
            attempted++;
        return attempted;
    }
}
