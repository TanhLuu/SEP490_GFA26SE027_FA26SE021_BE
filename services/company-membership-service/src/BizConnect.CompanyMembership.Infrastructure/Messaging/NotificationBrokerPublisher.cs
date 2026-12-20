using BizConnect.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
public sealed class NotificationBrokerUnavailableException : Exception
{
    public NotificationBrokerUnavailableException() : base("NOTIFICATION_BROKER_UNAVAILABLE")
    {
    }
}

/// <summary>Confirmed publication only. When enabled, a broker failure never falls back to HTTP.
/// The publishing mechanics live in BizConnect.Messaging.RabbitMqNotificationPublisher.</summary>
public sealed class NotificationBrokerPublisher(IConfiguration config, IHostEnvironment environment) : IAsyncDisposable
{
    private const string Producer = "company-membership-service";
    private readonly RabbitMqNotificationPublisher publisher = new(config, environment, Producer, () => new NotificationBrokerUnavailableException());
    public bool Enabled => publisher.Enabled;

    public Task<bool> TryPublishAsync(Guid eventId, Guid? tenantId, string kind, object payload, CancellationToken ct) =>
        publisher.TryPublishAsync(eventId, tenantId, kind, payload, ct);

    public static ConnectionFactory Factory(IConfiguration config, IHostEnvironment environment, string name) =>
        RabbitMqNotificationBroker.Factory(config, environment, name);

    public ValueTask DisposeAsync() => publisher.DisposeAsync();
}
