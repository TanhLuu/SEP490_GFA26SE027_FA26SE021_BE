using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.Messaging;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.CreateInAppNotification;
using BizConnect.Tenancy;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BizConnect.Notification.Infrastructure.Messaging;

/// <summary>Broker identity selects the producer. ACK only after the existing durable idempotent store commits.</summary>
public sealed class NotificationBrokerWorker(IServiceScopeFactory scopes, IConfiguration config, IHostEnvironment environment,
    ILogger<NotificationBrokerWorker> logger) : BackgroundService
{
    public const string Queue = "notification.deliveries.v1";
    public const string DeadLetterQueue = "notification.deliveries.dlq.v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 16 };
    private sealed record Envelope(int Version, string Producer, Guid EventId, Guid? TenantId, string Kind, JsonElement Payload);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue("NotificationBroker:Enabled", false)) return;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var connection = await RabbitMqNotificationBroker.Factory(config, environment, "notification-service").CreateConnectionAsync(ct);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
                await channel.ExchangeDeclareAsync("bizconnect.events.v1", ExchangeType.Topic, true, false, cancellationToken: ct);
                await channel.ExchangeDeclareAsync("bizconnect.dlx.v1", ExchangeType.Topic, true, false, cancellationToken: ct);
                await channel.QueueDeclareAsync(DeadLetterQueue, true, false, false, cancellationToken: ct);
                await channel.QueueBindAsync(DeadLetterQueue, "bizconnect.dlx.v1", Queue, cancellationToken: ct);
                await channel.QueueDeclareAsync(Queue, true, false, false, new Dictionary<string,object?> {
                    ["x-dead-letter-exchange"]="bizconnect.dlx.v1", ["x-dead-letter-routing-key"]=Queue }, cancellationToken: ct);
                var identities = new[] { config["RabbitMQ:UserName"], config["NotificationBroker:Publishers:company-membership-service"],
                    config["NotificationBroker:Publishers:community-event-service"] };
                if (identities.Any(x => string.IsNullOrWhiteSpace(x) || x == "guest") || identities.Distinct(StringComparer.Ordinal).Count() != 3)
                    throw new InvalidOperationException("NOTIFICATION_BROKER_IDENTITIES_MUST_BE_DISTINCT");
                foreach (var producer in new[] { "company-membership-service", "community-event-service" })
                {
                    if (string.IsNullOrWhiteSpace(config[$"NotificationBroker:Publishers:{producer}"]))
                        throw new InvalidOperationException("NOTIFICATION_BROKER_PUBLISHER_NOT_CONFIGURED");
                    await channel.QueueBindAsync(Queue, "bizconnect.events.v1", $"notification.{producer}.in_app.v1", cancellationToken: ct);
                }
                await channel.QueueBindAsync(Queue, "bizconnect.events.v1", "notification.company-membership-service.company_email.v1", cancellationToken: ct);
                await channel.BasicQosAsync(0, 1, false, ct);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, args) => ReceiveAsync(channel, args, ct);
                await channel.BasicConsumeAsync(Queue, false, consumer, ct);
                while (channel.IsOpen && !ct.IsCancellationRequested) await Task.Delay(1000, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch { logger.LogWarning("Notification broker intake deferred. Category={Category}", "BROKER_OR_STORAGE_UNAVAILABLE"); }
            try { await Task.Delay(TimeSpan.FromSeconds(3), ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
        }
    }

    private async Task ReceiveAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken ct)
    {
        try
        {
            if (args.Body.Length > 65536) throw new JsonException();
            var envelope = JsonSerializer.Deserialize<Envelope>(args.Body.Span, Json) ?? throw new JsonException();
            if (envelope.Version != 1 || envelope.EventId == Guid.Empty || envelope.TenantId == Guid.Empty ||
                envelope.Kind is not ("IN_APP" or "COMPANY_EMAIL") || envelope.Payload.ValueKind != JsonValueKind.Object ||
                envelope.Producer is not ("company-membership-service" or "community-event-service") ||
                args.BasicProperties.UserId != config[$"NotificationBroker:Publishers:{envelope.Producer}"] ||
                args.BasicProperties.AppId != envelope.Producer || args.BasicProperties.MessageId != envelope.EventId.ToString("D") ||
                args.BasicProperties.ContentType != "application/json" || !args.BasicProperties.Persistent || args.BasicProperties.Type != envelope.Kind ||
                args.Exchange != "bizconnect.events.v1" ||
                args.RoutingKey != $"notification.{envelope.Producer}.{envelope.Kind.ToLowerInvariant()}.v1" ||
                envelope.Producer == "community-event-service" && envelope.TenantId is null)
                throw new JsonException();
            using var data = envelope.TenantId is { } tenant ? TenantData.ForTenant(tenant) : TenantData.ForSystem();
            await using var scope = scopes.CreateAsyncScope();
            if (envelope.Kind == "IN_APP")
            {
                var input = envelope.Payload.Deserialize<InAppNotificationRequest>(Json) ?? throw new JsonException();
                if (input.EventId != envelope.EventId || input.TenantId != envelope.TenantId ||
                    envelope.TenantId is null && input.TopicCode is not ("COMPANY_STATUS_CHANGED" or "COMPANY_VERIFICATION_UPDATED" or "BUSINESS_REGISTRATION_DECIDED")) throw new JsonException();
                await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new CreateInAppNotificationCommand(envelope.Producer, input), ct);
            }
            else if (envelope.Kind == "COMPANY_EMAIL" && envelope.Producer == "company-membership-service" && envelope.TenantId is not null)
            {
                var input = envelope.Payload.Deserialize<InternalEmailDelivery>(Json) ?? throw new JsonException();
                if (input.RequestId != envelope.EventId || input.TemplateCode != "MEMBERSHIP_RENEWAL_REMINDER" ||
                    input.CorrelationId is not { Length: > 0 and <= 64 } ||
                    !input.CorrelationId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')) throw new JsonException();
                var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new DeliverEmailCommand(new(
                    input.RequestId, input.TemplateCode, input.RecipientAccountId, input.RecipientEmail, input.RecipientDisplayName,
                    input.TemplateVariables, Guid.TryParse(input.CorrelationId, out var correlation) ? correlation : null)), ct);
                if (result.DeliveryAttemptId is null)
                    throw new AdminFault(result.Code is "EMAIL_DELIVERY_STORAGE_UNAVAILABLE" ? 503 : 400, result.Code);
            }
            else throw new JsonException();
            await channel.BasicAckAsync(args.DeliveryTag, false, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is JsonException || error is AdminFault { Status: >= 400 and < 500 })
        {
            // Malformed/unauthorized poison messages are retained in the DLQ, never retried as a different identity.
            await channel.BasicRejectAsync(args.DeliveryTag, false, ct);
        }
        catch
        {
            logger.LogWarning("Notification intake deferred; durable receipt not confirmed.");
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
            await channel.BasicNackAsync(args.DeliveryTag, false, true, ct);
        }
    }
}
