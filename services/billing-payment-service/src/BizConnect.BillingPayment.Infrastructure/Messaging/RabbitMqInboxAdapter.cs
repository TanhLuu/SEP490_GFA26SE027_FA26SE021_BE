using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.Messaging;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Application.Common;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BizConnect.BillingPayment.Infrastructure.Messaging;
public sealed class RabbitMqInboxAdapter(IServiceScopeFactory scopes, RabbitMqOptions options, TimeProvider clock, ILogger<RabbitMqInboxAdapter> logger)
{
    public static IntegrationEnvelope? Validate(ReadOnlyMemory<byte> body, IReadOnlyBasicProperties properties, string routingKey, IEnumerable<RabbitMqBinding> bindings)
    {
        if (body.Length is 0 or > 70000 || properties.ContentType != "application/json" || properties.ContentEncoding != "utf-8")
            return null;
        try
        {
            var envelope = JsonSerializer.Deserialize<IntegrationEnvelope>(body.Span, IntegrationEnvelope.Json);
            if (envelope is null)
                return null;
            envelope.Validate();
            return properties.MessageId == envelope.EventId.ToString("D") && properties.Type == envelope.EventType && routingKey == envelope.EventType && bindings.Any(b => b.EventType == envelope.EventType && b.PayloadVersion == envelope.PayloadVersion && b.ProducerService == envelope.ProducerService && b.AuthenticatedUser == properties.UserId) ? envelope : null;
        }
        catch (Exception e)when (e is JsonException or Application.Common.BillingException or ArgumentException)
        {
            return null;
        }
    }

    public async Task<string> StartAsync(IChannel channel, CancellationToken ct)
    {
        await RabbitMqConnection.DeclareExchangesAsync(channel, ct);
        await channel.QueueDeclareAsync(options.InboxDeadLetterQueue, true, false, false, cancellationToken: ct);
        await channel.QueueBindAsync(options.InboxDeadLetterQueue, RabbitMqOptions.DeadLetterExchange, options.InboxQueue, cancellationToken: ct);
        await channel.QueueDeclareAsync(options.InboxQueue, true, false, false, new Dictionary<string, object?> { ["x-dead-letter-exchange"] = RabbitMqOptions.DeadLetterExchange, ["x-dead-letter-routing-key"] = options.InboxQueue }, cancellationToken: ct);
        foreach (var binding in options.Bindings)
            await channel.QueueBindAsync(options.InboxQueue, RabbitMqOptions.EventExchange, binding.EventType, cancellationToken: ct);
        await channel.BasicQosAsync(0, 1, false, ct);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, args) =>
        {
            // RabbitMQ owns this memory only until the callback returns. No unbounded queue or fire-and-forget handler.
            await ReceiveAsync(channel, args.Body, args.BasicProperties, args.RoutingKey, args.DeliveryTag, args.Redelivered, ct);
        };
        return await channel.BasicConsumeAsync(options.InboxQueue, false, consumer, ct);
    }

    public async Task ReceiveAsync(IChannel channel, ReadOnlyMemory<byte> body, IReadOnlyBasicProperties properties, string routingKey, ulong deliveryTag, bool redelivered, CancellationToken ct)
    {
        var envelope = Validate(body, properties, routingKey, options.Bindings);
        if (envelope is null)
        {
            logger.LogWarning("Broker delivery rejected. Category={Category}", "INVALID_INBOX_CONTRACT");
            await channel.BasicRejectAsync(deliveryTag, false, ct);
            return;
        }

        InboxOutcome outcome;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var handlers = scope.ServiceProvider.GetServices<IIntegrationEventHandler>();
            if (handlers.Count(h => h.ProducerService == envelope.ProducerService && h.EventType == envelope.EventType && h.PayloadVersion == envelope.PayloadVersion) != 1)
            {
                await channel.BasicRejectAsync(deliveryTag, false, ct);
                return;
            }

            outcome = await scope.ServiceProvider.GetRequiredService<IInboxProcessor>().DispatchVerifiedAsync(envelope.ProducerService, envelope, ct);
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        } // Channel shutdown requeues unacked delivery.
        catch (Exception)
        {
            logger.LogWarning("Broker intake deferred. EventId={EventId}; Category={Category}", envelope.EventId, "INBOX_NOT_DURABLE");
            // No durable intake: one delayed broker redelivery, then DLQ. Redelivered may also follow shutdown;
            // terminal DLQ is inspectable/recoverable, never a silent ACK or an infinite hot requeue loop.
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
            await channel.BasicNackAsync(deliveryTag, false, !redelivered, ct);
            return;
        }

        if (outcome is InboxOutcome.Processed or InboxOutcome.Duplicate or InboxOutcome.Retry)
            await channel.BasicAckAsync(deliveryTag, false, ct);
        else
            await channel.BasicRejectAsync(deliveryTag, false, ct);
    // Retry means a committed Inbox owns the payload and bounded application backoff. Broker ACK
    // is safe only because RetryDueAsync is registered with this consumer, including restart recovery.
    }

    public async Task<int> RetryDueAsync(CancellationToken ct)
    {
        var count = 0;
        foreach (var binding in options.Bindings)
        {
            await using var scope = scopes.CreateAsyncScope();
            if (scope.ServiceProvider.GetServices<IIntegrationEventHandler>().Count(h => h.EventType == binding.EventType && h.PayloadVersion == binding.PayloadVersion && h.ProducerService == binding.ProducerService) != 1)
                continue;
            var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
            var now = clock.GetUtcNow();
            var rows = await db.InboxMessages.FromSqlInterpolated($"""
                SELECT * FROM "InboxMessage" WHERE status IN ('PENDING','FAILED') AND retry_count<8
                AND CASE WHEN pg_input_is_valid(last_error,'jsonb') THEN CASE WHEN
                pg_input_is_valid(last_error::jsonb->>'nextAttemptAt','timestamptz') THEN
                (last_error::jsonb->>'nextAttemptAt')::timestamptz <= {now} ELSE TRUE END ELSE TRUE END
                """).AsNoTracking().Where(x => x.EventType == binding.EventType && x.PayloadVersion == binding.PayloadVersion && x.ProducerService == binding.ProducerService).OrderBy(x => x.ReceivedAt).ThenBy(x => x.EventId).Take(20).ToListAsync(ct);
            foreach (var row in rows)
            {
                using var payload = JsonDocument.Parse(row.Payload);
                var envelope = new IntegrationEnvelope(row.EventId, row.EventType, row.PayloadVersion, row.OccurredAt, row.ProducerService, row.AggregateType, row.AggregateId, payload.RootElement.Clone());
                await scope.ServiceProvider.GetRequiredService<IInboxProcessor>().DispatchVerifiedAsync(row.ProducerService, envelope, ct);
                count++;
            }
        }

        return count;
    }
}

public sealed class RabbitMqInboxWorker(RabbitMqConnection connection, RabbitMqOptions options, RabbitMqInboxAdapter adapter, ILogger<RabbitMqInboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.InboxEnabled)
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Durable application retry remains runnable during a broker outage.
                await adapter.RetryDueAsync(stoppingToken);
                await using var channel = await connection.OpenChannelAsync(false, stoppingToken);
                await adapter.StartAsync(channel, stoppingToken);
                while (channel.IsOpen && !stoppingToken.IsCancellationRequested)
                {
                    await adapter.RetryDueAsync(stoppingToken);
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Inbox transport deferred. Category={Category}", "BROKER_OR_INBOX_UNAVAILABLE");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(options.RecoverySeconds is >= 1 and <= 60 ? options.RecoverySeconds : 5), stoppingToken);
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
