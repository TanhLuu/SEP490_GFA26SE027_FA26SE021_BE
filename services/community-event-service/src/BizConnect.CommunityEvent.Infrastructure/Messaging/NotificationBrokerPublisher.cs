using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.Messaging;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace BizConnect.CommunityEvent.Infrastructure.Messaging;
/// <summary>Confirmed publication only. When enabled, a broker failure never falls back to HTTP.
/// The publishing mechanics live in BizConnect.Messaging.RabbitMqNotificationPublisher.</summary>
public sealed class NotificationBrokerPublisher(IConfiguration config, IHostEnvironment environment) : IAsyncDisposable
{
    private const string Producer = "community-event-service";
    private readonly RabbitMqNotificationPublisher publisher = new(config, environment, Producer, () => new NotificationBrokerUnavailableException(), stringEnums: true);
    public bool Enabled => publisher.Enabled;

    public Task<bool> TryPublishAsync(Guid eventId, Guid? tenantId, string kind, object payload, CancellationToken ct) =>
        publisher.TryPublishAsync(eventId, tenantId, kind, payload, ct);

    // Kept as a pure serializer so the exact broker contract can be tested without a live broker.
    public static byte[] SerializeEnvelope(Guid eventId, Guid? tenantId, string kind, object payload) =>
        RabbitMqNotificationPublisher.SerializeEnvelope(eventId, tenantId, kind, payload, Producer, stringEnums: true);

    public static ConnectionFactory Factory(IConfiguration config, IHostEnvironment environment, string name) =>
        RabbitMqNotificationBroker.Factory(config, environment, name);

    public ValueTask DisposeAsync() => publisher.DisposeAsync();
}
