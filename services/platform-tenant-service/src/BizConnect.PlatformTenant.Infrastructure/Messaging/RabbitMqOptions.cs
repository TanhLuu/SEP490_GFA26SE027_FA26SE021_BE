using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;
using System.Net.Security;
using System.Security.Authentication;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
// Operational secrets are externally injected; never serialize or log this object.
public sealed class RabbitMqOptions
{
    public const string EventExchange = "bizconnect.events.v1";
    public const string DeadLetterExchange = "bizconnect.dlx.v1";
    public bool Enabled { get; set; }
    public string HostName { get; set; } = "";
    public int Port { get; set; } = 5671;
    public string VirtualHost { get; set; } = "";
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public bool TlsEnabled { get; set; } = true;
    public string TlsServerName { get; set; } = "";
    public string ConnectionName { get; set; } = "platform-tenant-service";
    public int TimeoutSeconds { get; set; } = 5;
    public int RecoverySeconds { get; set; } = 5;
    public bool InboxEnabled { get; set; }
    public string InboxQueue { get; set; } = "";
    public string InboxDeadLetterQueue { get; set; } = "";
    public RabbitMqBinding[] Bindings { get; set; } = [];

    private bool parseValid = true;
    private static bool Name(string value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl);
    public bool Valid(string environment) => parseValid && Enabled && Name(HostName, 253) && Port is> 0 and <= 65535 && Name(VirtualHost, 200) && Name(UserName, 100) && Name(Password, 1024) && UserName != "guest" && Name(ConnectionName, 100) && TimeoutSeconds is >= 1 and <= 60 && RecoverySeconds is >= 1 and <= 60 && (TlsEnabled ? Name(TlsServerName, 253) : environment is "Development" or "Testing") && (!InboxEnabled || Name(InboxQueue, 200) && Name(InboxDeadLetterQueue, 200) && InboxQueue != InboxDeadLetterQueue && Bindings.Length is> 0 and <= 20 && Bindings.All(b => Name(b.EventType, 150) && !b.EventType.Contains('*') && !b.EventType.Contains('#') && b.PayloadVersion > 0 && Name(b.ProducerService, 100) && Name(b.AuthenticatedUser, 100) && b.AuthenticatedUser != "guest") && Bindings.Select(b => b.EventType).Distinct(StringComparer.Ordinal).Count() == Bindings.Length);
    public static RabbitMqOptions Read(IConfiguration configuration)
    {
        try
        {
            return configuration.GetSection("RabbitMQ").Get<RabbitMqOptions>() ?? new();
        }
        catch (Exception e)when (e is InvalidOperationException or ArgumentException)
        {
            return new()
            {
                Enabled = true,
                parseValid = false
            };
        }
    }

    public ConnectionFactory Factory() => new()
    {
        HostName = HostName,
        Port = Port,
        VirtualHost = VirtualHost,
        UserName = UserName,
        Password = Password,
        ClientProvidedName = ConnectionName,
        AutomaticRecoveryEnabled = true,
        TopologyRecoveryEnabled = true,
        NetworkRecoveryInterval = TimeSpan.FromSeconds(RecoverySeconds),
        RequestedHeartbeat = TimeSpan.FromSeconds(5),
        RequestedConnectionTimeout = TimeSpan.FromSeconds(TimeoutSeconds),
        ContinuationTimeout = TimeSpan.FromSeconds(TimeoutSeconds),
        HandshakeContinuationTimeout = TimeSpan.FromSeconds(TimeoutSeconds),
        ConsumerDispatchConcurrency = 1,
        Ssl = new SslOption
        {
            Enabled = TlsEnabled,
            ServerName = TlsServerName,
            Version = SslProtocols.Tls12 | SslProtocols.Tls13,
            AcceptablePolicyErrors = SslPolicyErrors.None,
            CheckCertificateRevocation = true
        }
    };
}

public sealed class RabbitMqBinding
{
    public string EventType { get; set; } = "";
    public int PayloadVersion { get; set; }
    public string ProducerService { get; set; } = "";
    // RabbitMQ validates BasicProperties.UserId against the authenticated publisher.
    // Deployment MUST prohibit the impersonator tag and enforce per-service publish ACLs.
    public string AuthenticatedUser { get; set; } = "";
}
