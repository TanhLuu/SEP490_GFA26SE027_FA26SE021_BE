using BizConnect.CommunityEvent.Application.Features.Announcements;
using System.Text.Json;
using System.Security.Authentication;
using RabbitMQ.Client;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
/// <summary>Confirmed publication only. When enabled, a broker failure never falls back to HTTP.</summary>
public sealed class NotificationBrokerPublisher(IConfiguration config, IHostEnvironment environment) : IAsyncDisposable
{
    private const string Producer = "community-event-service";
    private readonly SemaphoreSlim gate = new(1, 1);
    private IConnection? connection;
    public bool Enabled => config.GetValue("NotificationBroker:Enabled", false);

    public async Task<bool> TryPublishAsync(Guid eventId, Guid? tenantId, string kind, object payload, CancellationToken ct)
    {
        if (!Enabled)
            return false;
        if (!BizConnect.Tenancy.TenantData.Current.System && BizConnect.Tenancy.TenantData.Current.TenantId != tenantId)
            throw new InvalidOperationException("NOTIFICATION_BROKER_TENANT_MISMATCH");
        if (eventId == Guid.Empty || tenantId == Guid.Empty || kind is not ("IN_APP" or "COMPANY_EMAIL"))
            throw new InvalidOperationException("NOTIFICATION_BROKER_INVALID_MESSAGE");
        var body = SerializeEnvelope(eventId, tenantId, kind, payload);
        if (body.Length > 65536)
            throw new InvalidOperationException("NOTIFICATION_BROKER_INVALID_MESSAGE");
        await gate.WaitAsync(ct);
        try
        {
            if (connection is not { IsOpen: true })
            {
                if (connection is not null)
                    await connection.DisposeAsync();
                connection = await Factory(config, environment, Producer).CreateConnectionAsync(ct);
            }

            await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
            await channel.ExchangeDeclareAsync("bizconnect.events.v1", ExchangeType.Topic, true, false, cancellationToken: ct);
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                Persistent = true,
                AppId = Producer,
                UserId = config["RabbitMQ:UserName"],
                MessageId = eventId.ToString("D"),
                Type = kind
            };
            await channel.BasicPublishAsync("bizconnect.events.v1", $"notification.{Producer}.{kind.ToLowerInvariant()}.v1", true, properties, body, ct);
            return true;
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            throw new NotificationBrokerUnavailableException();
        }
        finally
        {
            gate.Release();
        }
    }

    // Kept as a pure serializer so the exact broker contract can be tested without a live broker.
    public static byte[] SerializeEnvelope(Guid eventId, Guid? tenantId, string kind, object payload) => JsonSerializer.SerializeToUtf8Bytes(new { version = 1, producer = Producer, eventId, tenantId, kind, payload }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(allowIntegerValues: false) } });
    public static ConnectionFactory Factory(IConfiguration config, IHostEnvironment environment, string name)
    {
        var host = config["RabbitMQ:HostName"];
        var user = config["RabbitMQ:UserName"];
        var password = config["RabbitMQ:Password"];
        var vhost = config["RabbitMQ:VirtualHost"];
        var tls = config.GetValue("RabbitMQ:TlsEnabled", true);
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(vhost) || string.IsNullOrWhiteSpace(user) || user == "guest" || string.IsNullOrWhiteSpace(password) || (!tls && !environment.IsDevelopment() && environment.EnvironmentName != "Testing"))
            throw new InvalidOperationException("NOTIFICATION_BROKER_NOT_CONFIGURED");
        var factory = new ConnectionFactory
        {
            HostName = host,
            Port = config.GetValue("RabbitMQ:Port", tls ? 5671 : 5672),
            UserName = user,
            Password = password,
            VirtualHost = vhost,
            ClientProvidedName = name,
            AutomaticRecoveryEnabled = false,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
            ContinuationTimeout = TimeSpan.FromSeconds(5),
            RequestedHeartbeat = TimeSpan.FromSeconds(10)
        };
        if (tls)
        {
            var server = config["RabbitMQ:TlsServerName"];
            if (string.IsNullOrWhiteSpace(server))
                throw new InvalidOperationException("NOTIFICATION_BROKER_NOT_CONFIGURED");
            factory.Ssl = new SslOption
            {
                ServerName = server,
                Enabled = true,
                Version = SslProtocols.Tls12 | SslProtocols.Tls13
            };
        }

        return factory;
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
