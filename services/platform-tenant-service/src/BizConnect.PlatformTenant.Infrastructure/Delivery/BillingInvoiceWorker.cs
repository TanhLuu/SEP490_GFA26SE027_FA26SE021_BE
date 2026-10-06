using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BizConnect.PlatformTenant.Infrastructure.Delivery;

public sealed class BillingInvoiceWorker(IServiceScopeFactory scopes, RabbitMqOptions options, IHostEnvironment environment,
    TimeProvider clock, ILogger<BillingInvoiceWorker> logger) : BackgroundService
{
    public static BillingInvoiceEnvelope? Validate(ReadOnlyMemory<byte> body, IReadOnlyBasicProperties properties,
        string routingKey, string publisher)
    {
        if (body.Length is 0 or > 70000 || properties.ContentType != "application/json" || properties.ContentEncoding != "utf-8"
            || properties.UserId != publisher || routingKey != BillingInvoiceEnvelope.Type) return null;
        try
        {
            var envelope = JsonSerializer.Deserialize<BillingInvoiceEnvelope>(body.Span, BillingInvoiceEnvelope.Json);
            return envelope is not null && envelope.Valid() && properties.MessageId == envelope.EventId.ToString("D")
                && properties.Type == envelope.EventType ? envelope : null;
        }
        catch (JsonException) { return null; }
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.InboxEnabled) return;
        if (!options.Valid(environment.EnvironmentName) || options.Bindings.Length != 1
            || options.Bindings[0].EventType != BillingInvoiceEnvelope.Type || options.Bindings[0].PayloadVersion != 1
            || options.Bindings[0].ProducerService != "billing-payment-service" || options.Bindings[0].AuthenticatedUser == options.UserName)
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
                await channel.QueueDeclareAsync(options.InboxQueue, true, false, false, new Dictionary<string, object?>
                    { ["x-dead-letter-exchange"] = RabbitMqOptions.DeadLetterExchange, ["x-dead-letter-routing-key"] = options.InboxQueue }, cancellationToken: ct);
                await channel.QueueBindAsync(options.InboxQueue, RabbitMqOptions.EventExchange, BillingInvoiceEnvelope.Type, cancellationToken: ct);
                await channel.BasicQosAsync(0, 1, false, ct);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, args) =>
                {
                    var envelope = Validate(args.Body, args.BasicProperties, args.RoutingKey, options.Bindings[0].AuthenticatedUser);
                    if (envelope is null) { await channel.BasicRejectAsync(args.DeliveryTag, false, ct); return; }
                    try
                    {
                        await ProcessAsync(envelope, ct);
                        await channel.BasicAckAsync(args.DeliveryTag, false, ct); // Only after domain or durable retry commit.
                    }
                    catch (Exception error) when (error is JsonException or ApplicationValidationException or ConflictException)
                    { await channel.BasicRejectAsync(args.DeliveryTag, false, ct); }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                    catch (Exception)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(2), ct);
                        await channel.BasicNackAsync(args.DeliveryTag, false, !args.Redelivered, ct);
                    }
                };
                await channel.BasicConsumeAsync(options.InboxQueue, false, consumer, ct);
                while (channel.IsOpen && !ct.IsCancellationRequested)
                {
                    await RetryAsync(ct);
                    await Task.Delay(TimeSpan.FromSeconds(2), ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Billing event transport deferred; durable messages remain recoverable."); }
            await Task.Delay(TimeSpan.FromSeconds(options.RecoverySeconds), ct);
        }
    }
    private async Task ProcessAsync(BillingInvoiceEnvelope envelope, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<BillingInvoiceEvents>();
        try { await handler.ProcessAsync(envelope, ct); }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested)
        { await handler.RecordRetryAsync(envelope, ct); }
    }
    private async Task RetryAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var rows = await db.InboxMessages.AsNoTracking().Where(x => x.EventType == BillingInvoiceEnvelope.Type
            && x.ProducerService == "billing-payment-service" && x.Status == InboxMessageStatus.FAILED && x.RetryCount < 8)
            .OrderBy(x => x.ReceivedAt).Take(50).ToArrayAsync(ct);
        foreach (var row in rows)
        {
            try
            {
                using var metadata = JsonDocument.Parse(row.LastError ?? "{}");
                if (!metadata.RootElement.TryGetProperty("nextAttemptAt", out var next) || !next.TryGetDateTimeOffset(out var at) || at > clock.GetUtcNow()) continue;
                await ProcessAsync(JsonSerializer.Deserialize<BillingInvoiceEnvelope>(row.Payload, BillingInvoiceEnvelope.Json)!, ct);
            }
            catch (Exception error) when (error is JsonException or ApplicationValidationException or ConflictException)
            {
                await db.InboxMessages.Where(x => x.EventId == row.EventId && x.Status == InboxMessageStatus.FAILED)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.RetryCount, 8).SetProperty(x => x.LastError, "BILLING_EVENT_REQUIRES_REVIEW"), ct);
            }
        }
    }
}
