using System.Security.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace BizConnect.Notification.Infrastructure.Messaging;

public static class NotificationBrokerConnection
{
    public static ConnectionFactory Factory(IConfiguration config, IHostEnvironment environment, string name)
    {
        var host = config["RabbitMQ:HostName"]; var user = config["RabbitMQ:UserName"]; var password = config["RabbitMQ:Password"];
        var vhost = config["RabbitMQ:VirtualHost"]; var tls = config.GetValue("RabbitMQ:TlsEnabled", true);
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(vhost) || string.IsNullOrWhiteSpace(user) || user == "guest" ||
            string.IsNullOrWhiteSpace(password) || (!tls && !environment.IsDevelopment() && environment.EnvironmentName != "Testing"))
            throw new InvalidOperationException("NOTIFICATION_BROKER_NOT_CONFIGURED");
        var factory = new ConnectionFactory { HostName = host, Port = config.GetValue("RabbitMQ:Port", tls ? 5671 : 5672),
            UserName = user, Password = password, VirtualHost = vhost, ClientProvidedName = name,
            AutomaticRecoveryEnabled = false, RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
            ContinuationTimeout = TimeSpan.FromSeconds(5), RequestedHeartbeat = TimeSpan.FromSeconds(10) };
        if (tls)
        {
            var server = config["RabbitMQ:TlsServerName"];
            if (string.IsNullOrWhiteSpace(server)) throw new InvalidOperationException("NOTIFICATION_BROKER_NOT_CONFIGURED");
            factory.Ssl = new SslOption { ServerName = server, Enabled = true, Version = SslProtocols.Tls12 | SslProtocols.Tls13 };
        }
        return factory;
    }

}
