using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using MediatR;
namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
public sealed class BillingInboxConsumer(IServiceScopeFactory scopes, RabbitMqOptions options, TimeProvider clock, ILogger<BillingInboxConsumer> logger)
{
    private int consuming;
    public bool IsConsuming => Volatile.Read(ref consuming) == 1;

    public async Task StartAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(options.Exchange, ExchangeType.Topic, true, false, cancellationToken: ct);
        await channel.ExchangeDeclareAsync(options.DeadLetterExchange, ExchangeType.Topic, true, false, cancellationToken: ct);
        await channel.QueueDeclareAsync(options.DeadLetterQueue, true, false, false, cancellationToken: ct);
        await channel.QueueBindAsync(options.DeadLetterQueue, options.DeadLetterExchange, options.Queue, cancellationToken: ct);
        await channel.QueueDeclareAsync(options.Queue, true, false, false, new Dictionary<string, object?> { ["x-dead-letter-exchange"] = options.DeadLetterExchange, ["x-dead-letter-routing-key"] = options.Queue }, cancellationToken: ct);
        await channel.QueueBindAsync(options.Queue, options.Exchange, RabbitMqOptions.EventType, cancellationToken: ct);
        await channel.QueueBindAsync(options.Queue, options.Exchange, BillingInvoiceIssuedHandlerActions.EventType, cancellationToken: ct);
        await channel.BasicQosAsync(0, options.Prefetch, false, ct);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, args) => await ReceiveAsync(channel, args.Body, args.BasicProperties, args.RoutingKey, args.DeliveryTag, args.Redelivered, ct);
        consumer.UnregisteredAsync += (_, _) =>
        {
            MarkStopped();
            return Task.CompletedTask;
        };
        channel.ChannelShutdownAsync += (_, _) =>
        {
            MarkStopped();
            return Task.CompletedTask;
        };
        await channel.BasicConsumeAsync(options.Queue, false, consumer, ct);
        Volatile.Write(ref consuming, 1);
    }

    public void MarkStopped() => Volatile.Write(ref consuming, 0);
    public async Task ReceiveAsync(IChannel channel, ReadOnlyMemory<byte> body, IReadOnlyBasicProperties properties, string routingKey, ulong tag, bool redelivered, CancellationToken ct)
    {
        // Callback memory belongs to RabbitMQ until return. Await transaction commit, never fire-and-forget.
        var message = BillingBrokerContract.Validate(body, properties, routingKey, options.BillingPublisherUser);
        if (message is null)
        {
            await channel.BasicRejectAsync(tag, false, ct);
            return;
        }

        BillingEventResult result;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            using var data = BizConnect.Tenancy.TenantData.ForMessage(message.Payload);
            if (scope.ServiceProvider.GetService<BizConnect.Tenancy.TenantSchemaSettings>()?.Mode == BizConnect.Tenancy.TenantStorageMode.Isolated)
            {
                var tenant = BizConnect.Tenancy.TenantData.Current.TenantId;
                if (tenant is null || await scope.ServiceProvider.GetRequiredService<BizConnect.Tenancy.ITenantSchemaLookup>().ReadySchemaAsync(tenant.Value, ct)is null)
                    throw new BizConnect.Tenancy.TenantStorageUnavailableException(tenant ?? Guid.Empty);
            }

            result = message.EventType == BillingInvoiceIssuedHandlerActions.EventType ? await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle.BillingIssuedHandleCommand(message), ct) : await scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling.BillingStatusHandleVerifiedBillingCommand(message), ct);
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)when (BizConnect.Tenancy.TenantStorageUnavailableException.IsCause(error))
        {
            // Provisioning can take longer than one redelivery. Keep the original event retryable until READY.
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
            await channel.BasicNackAsync(tag, false, true, ct);
            return;
        }
        catch (Exception)
        {
            logger.LogWarning("Billing intake deferred. EventId={EventId}; Category={Category}", message.EventId, "INBOX_NOT_DURABLE");
            // One delayed broker redelivery before inspectable DLQ; never ACK an uncommitted transaction.
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
            await channel.BasicNackAsync(tag, false, !redelivered, ct);
            return;
        }

        if (result.Processed || result.ErrorCode == "BILLING_EVENT_CORRELATION_MISMATCH")
            await channel.BasicAckAsync(tag, false, ct);
        else
            await channel.BasicRejectAsync(tag, false, ct);
    // Correlation failure is committed FAILED Inbox; bounded local retry owns the invoice provisioning race.
    // EVENT_ID_CONFLICT is not a proven duplicate. No simultaneous broker/application retry ownership.
    }

    public async Task RetryDueAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CompanyMembershipDbContext>();
        var now = clock.GetUtcNow();
        var rows = await db.InboxMessages.AsNoTracking().Where(x => x.Status == InboxStatus.FAILED && x.RetryCount < 8 && x.EventType == RabbitMqOptions.EventType && x.ProducerService == "billing-payment-service" && x.PayloadVersion == 1 && x.LastError == "BILLING_EVENT_CORRELATION_MISMATCH" && x.Payload != "{}").OrderBy(x => x.ReceivedAt).Take(20).ToListAsync(ct);
        foreach (var row in rows)
        {
            // Persisted received_at/retry_count provides restart-safe backoff without a migration.
            // Cumulative schedule: 5,15,35,...1275 seconds; 8 retries, FAILED retained for inspection.
            if (now < row.ReceivedAt.AddSeconds(5 * (Math.Pow(2, row.RetryCount + 1) - 1)))
                continue;
            await using var attempt = scopes.CreateAsyncScope();
            await attempt.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling.BillingStatusHandleVerifiedBillingCommand(new(row.EventId, row.EventType, row.PayloadVersion, row.Payload, row.OccurredAt), row.RetryCount), ct);
        }
    }
}

public sealed class BillingInboxWorker(RabbitMqConnection connection, RabbitMqOptions options, BillingInboxConsumer consumer, ILogger<BillingInboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await consumer.RetryDueAsync(stoppingToken);
                await using var channel = await connection.OpenChannelAsync(stoppingToken);
                await consumer.StartAsync(channel, stoppingToken);
                while (channel.IsOpen && consumer.IsConsuming && !stoppingToken.IsCancellationRequested)
                {
                    await consumer.RetryDueAsync(stoppingToken);
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (OperationCanceledException)when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Billing consumer deferred. Category={Category}", "BROKER_OR_INBOX_UNAVAILABLE");
            }
            finally
            {
                consumer.MarkStopped();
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
