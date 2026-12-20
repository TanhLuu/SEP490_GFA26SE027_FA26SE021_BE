using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace BizConnect.Messaging;

/// <summary>Confirmed publication of notification events to <c>bizconnect.events.v1</c>. When enabled, a broker
/// failure never falls back to HTTP. Shared by the community-event and company-membership publishers: each service
/// supplies its producer name, whether payload enums serialize as strings and its own unavailable exception.</summary>
public sealed class RabbitMqNotificationPublisher : IAsyncDisposable
{
    public const string EventExchange = "bizconnect.events.v1";

    private readonly IConfiguration config;
    private readonly IHostEnvironment environment;
    private readonly string producer;
    private readonly Func<Exception> unavailable;
    private readonly JsonSerializerOptions json;
    private readonly SemaphoreSlim gate = new(1, 1);
    private IConnection? connection;

    public RabbitMqNotificationPublisher(IConfiguration config, IHostEnvironment environment, string producer,
        Func<Exception> unavailable, bool stringEnums = false)
    {
        this.config = config;
        this.environment = environment;
        this.producer = producer;
        this.unavailable = unavailable;
        json = JsonOptions(stringEnums);
    }

    public bool Enabled => config.GetValue("NotificationBroker:Enabled", false);

    public async Task<bool> TryPublishAsync(Guid eventId, Guid? tenantId, string kind, object payload, CancellationToken ct)
    {
        if (!Enabled)
            return false;
        if (!BizConnect.Tenancy.TenantData.Current.System && BizConnect.Tenancy.TenantData.Current.TenantId != tenantId)
            throw new InvalidOperationException("NOTIFICATION_BROKER_TENANT_MISMATCH");
        if (eventId == Guid.Empty || tenantId == Guid.Empty || kind is not ("IN_APP" or "COMPANY_EMAIL"))
            throw new InvalidOperationException("NOTIFICATION_BROKER_INVALID_MESSAGE");
        var body = JsonSerializer.SerializeToUtf8Bytes(new { version = 1, producer, eventId, tenantId, kind, payload }, json);
        if (body.Length > 65536)
            throw new InvalidOperationException("NOTIFICATION_BROKER_INVALID_MESSAGE");
        await gate.WaitAsync(ct);
        try
        {
            if (connection is not { IsOpen: true })
            {
                if (connection is not null)
                    await connection.DisposeAsync();
                connection = await RabbitMqNotificationBroker.Factory(config, environment, producer).CreateConnectionAsync(ct);
            }

            await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
            await channel.ExchangeDeclareAsync(EventExchange, ExchangeType.Topic, true, false, cancellationToken: ct);
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                Persistent = true,
                AppId = producer,
                UserId = config["RabbitMQ:UserName"],
                MessageId = eventId.ToString("D"),
                Type = kind
            };
            await channel.BasicPublishAsync(EventExchange, $"notification.{producer}.{kind.ToLowerInvariant()}.v1", true, properties, body, ct);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            throw unavailable();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>The exact notification envelope used on the broker, serialized without a live broker (used by tests).</summary>
    public static byte[] SerializeEnvelope(Guid eventId, Guid? tenantId, string kind, object payload, string producer, bool stringEnums) =>
        JsonSerializer.SerializeToUtf8Bytes(new { version = 1, producer, eventId, tenantId, kind, payload }, JsonOptions(stringEnums));

    private static JsonSerializerOptions JsonOptions(bool stringEnums)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        if (stringEnums)
            options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }

    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (connection is not null)
                await connection.DisposeAsync();
        }
        finally
        {
            gate.Release();
            gate.Dispose();
        }
    }
}
