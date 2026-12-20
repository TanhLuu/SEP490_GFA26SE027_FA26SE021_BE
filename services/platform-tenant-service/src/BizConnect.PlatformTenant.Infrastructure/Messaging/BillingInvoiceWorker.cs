
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

using BizConnect.PlatformTenant.Application.Common;

using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed class BillingInvoiceWorker(IServiceScopeFactory scopes, RabbitMqOptions options, IHostEnvironment environment, ILogger<BillingInvoiceWorker> logger) : BackgroundService
{
    public static BillingInvoiceEnvelope? Validate(ReadOnlyMemory<byte> body, IReadOnlyBasicProperties properties, string routingKey, string publisher)
    {
        if (body.Length is 0 or > 70000 || properties.ContentType != "application/json" || properties.ContentEncoding != "utf-8" || properties.UserId != publisher || !BillingInvoiceEnvelope.Known(routingKey))
            return null;
        try
        {
            var envelope = JsonSerializer.Deserialize<BillingInvoiceEnvelope>(body.Span, BillingInvoiceEnvelope.Json);
            return envelope is not null && envelope.Valid() && envelope.EventType == routingKey && properties.MessageId == envelope.EventId.ToString("D") && properties.Type == envelope.EventType ? envelope : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.InboxEnabled)
            return;
        if (!options.Valid(environment.EnvironmentName) || options.Bindings.Length != 1 || options.Bindings[0].EventType != BillingInvoiceEnvelope.Type || options.Bindings[0].PayloadVersion != 1 || options.Bindings[0].ProducerService != "billing-payment-service" || options.Bindings[0].AuthenticatedUser == options.UserName)
            throw new InvalidOperationException("The Platform Billing broker contract is not configured.");
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await RetryAsync(ct); // Durable application retries also run while the broker is down.
                await using var connection = await options.Factory().CreateConnectionAsync(ct);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
                await channel.ExchangeDeclareAsync(RabbitMqOptions.EventExchange, ExchangeType.Topic, true, false, cancellationToken: ct);
                await channel.ExchangeDeclareAsync(RabbitMqOptions.DeadLetterExchange, ExchangeType.Topic, true, false, cancellationToken: ct);
                await channel.QueueDeclareAsync(options.InboxDeadLetterQueue, true, false, false, cancellationToken: ct);
                await channel.QueueBindAsync(options.InboxDeadLetterQueue, RabbitMqOptions.DeadLetterExchange, options.InboxQueue, cancellationToken: ct);
                await channel.QueueDeclareAsync(options.InboxQueue, true, false, false, new Dictionary<string, object?> { ["x-dead-letter-exchange"] = RabbitMqOptions.DeadLetterExchange, ["x-dead-letter-routing-key"] = options.InboxQueue }, cancellationToken: ct);
                await channel.QueueBindAsync(options.InboxQueue, RabbitMqOptions.EventExchange, BillingInvoiceEnvelope.Type, cancellationToken: ct);
                await channel.QueueBindAsync(options.InboxQueue, RabbitMqOptions.EventExchange, BillingInvoiceEnvelope.PayoutType, cancellationToken: ct);
                await channel.BasicQosAsync(0, 1, false, ct);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, args) =>
                {
                    var envelope = Validate(args.Body, args.BasicProperties, args.RoutingKey, options.Bindings[0].AuthenticatedUser);
                    if (envelope is null)
                    {
                        await channel.BasicRejectAsync(args.DeliveryTag, false, ct);
                        return;
                    }

                    try
                    {
                        await ProcessAsync(envelope, ct);
                        await channel.BasicAckAsync(args.DeliveryTag, false, ct); // Only after domain or durable retry commit.
                    }
                    catch (Exception error)when (BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox.ProcessBillingInboxCommandHandler.IsPermanent(error))
                    {
                        await channel.BasicRejectAsync(args.DeliveryTag, false, ct);
                    }
                    catch (OperationCanceledException)when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        // Every other failure is already recorded for a durable retry; reaching here means even that record
                        // could not be saved (the database is unavailable), so the message goes back to the queue rather
                        // than to the dead-letter queue, which nothing replays.
                        await Task.Delay(TimeSpan.FromSeconds(2), ct);
                        await channel.BasicNackAsync(args.DeliveryTag, false, true, ct);
                    }
                };
                await channel.BasicConsumeAsync(options.InboxQueue, false, consumer, ct);
                while (channel.IsOpen && !ct.IsCancellationRequested)
                {
                    await RetryAsync(ct);
                    await Task.Delay(TimeSpan.FromSeconds(2), ct);
                }
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception)
            {
                logger.LogWarning("Billing event transport deferred; durable messages remain recoverable.");
            }

            await Task.Delay(TimeSpan.FromSeconds(options.RecoverySeconds), ct);
        }
    }

    private async Task ProcessAsync(BillingInvoiceEnvelope envelope, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox.ProcessBillingInboxCommand(JsonSerializer.Serialize(envelope, BillingInvoiceEnvelope.Json)), ct);
    }

    private async Task RetryAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.RecoverBillingInbox.RecoverBillingInboxCommand(), ct);
    }
}
