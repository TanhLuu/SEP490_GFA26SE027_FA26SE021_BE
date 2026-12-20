using System.Security.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace BizConnect.Messaging;

/// <summary>Connection factory for the notification broker used by the community-event and company-membership
/// publishers and by the notification consumer. It reads the <c>RabbitMQ</c> keys directly, refuses plain HTTP-style
/// plaintext AMQP outside Development/Testing and refuses missing credentials or TLS server names with one fixed code.</summary>
public static class RabbitMqNotificationBroker
{
    public const string NotConfiguredCode = "NOTIFICATION_BROKER_NOT_CONFIGURED";

    public static ConnectionFactory Factory(IConfiguration config, IHostEnvironment environment, string clientProvidedName)
    {
        var host = config["RabbitMQ:HostName"]; var user = config["RabbitMQ:UserName"]; var password = config["RabbitMQ:Password"];
        var vhost = config["RabbitMQ:VirtualHost"]; var tls = config.GetValue("RabbitMQ:TlsEnabled", true);
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(vhost) || string.IsNullOrWhiteSpace(user) || user == "guest" ||
            string.IsNullOrWhiteSpace(password) || (!tls && !environment.IsDevelopment() && environment.EnvironmentName != "Testing"))
            throw new InvalidOperationException(NotConfiguredCode);
        var factory = new ConnectionFactory { HostName = host, Port = config.GetValue("RabbitMQ:Port", tls ? 5671 : 5672),
            UserName = user, Password = password, VirtualHost = vhost, ClientProvidedName = clientProvidedName,
            AutomaticRecoveryEnabled = false, RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
            ContinuationTimeout = TimeSpan.FromSeconds(5), RequestedHeartbeat = TimeSpan.FromSeconds(10) };
        if (tls)
        {
            var server = config["RabbitMQ:TlsServerName"];
            if (string.IsNullOrWhiteSpace(server)) throw new InvalidOperationException(NotConfiguredCode);
            factory.Ssl = new SslOption { ServerName = server, Enabled = true, Version = SslProtocols.Tls12 | SslProtocols.Tls13 };
        }
        return factory;
    }
}
