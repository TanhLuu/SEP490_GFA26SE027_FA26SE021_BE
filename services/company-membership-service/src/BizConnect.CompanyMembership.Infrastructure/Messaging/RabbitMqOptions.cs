using System.Net.Security;
using System.Security.Authentication;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace BizConnect.CompanyMembership.Infrastructure.Messaging;
// Secrets are externally injected. Never serialize or log this object.
public sealed class RabbitMqOptions
{
    public const string EventType = "billing.invoice.status_changed.v1";
    public bool Enabled { get; set; }
    public string HostName { get; set; } = "";
    public int Port { get; set; } = 5671;
    public string VirtualHost { get; set; } = "";
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public bool TlsEnabled { get; set; } = true;
    public string TlsServerName { get; set; } = "";
    public string ConnectionName { get; set; } = "company-membership-service";
    public string Exchange { get; set; } = "bizconnect.events.v1";
    public string Queue { get; set; } = "company-membership.billing-events.v1";
    public string DeadLetterExchange { get; set; } = "bizconnect.dlx.v1";
    public string DeadLetterQueue { get; set; } = "company-membership.billing-events.dlq.v1";
    public string BillingPublisherUser { get; set; } = "";
    public ushort Prefetch { get; set; } = 1;
    public int TimeoutSeconds { get; set; } = 5;
    public int RecoverySeconds { get; set; } = 5;

    private bool parseValid = true;
    private static bool Name(string value, int max) => !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl);
    public bool Valid(string environment) => parseValid && Enabled && Name(HostName, 253) && Port is> 0 and <= 65535 && Name(VirtualHost, 200) && Name(UserName, 100) && UserName != "guest" && Name(Password, 1024) && Name(ConnectionName, 100) && Name(BillingPublisherUser, 100) && BillingPublisherUser != "guest" && Exchange == "bizconnect.events.v1" && DeadLetterExchange == "bizconnect.dlx.v1" && Queue == "company-membership.billing-events.v1" && DeadLetterQueue == "company-membership.billing-events.dlq.v1" && Prefetch is >= 1 and <= 32 && TimeoutSeconds is >= 1 and <= 60 && RecoverySeconds is >= 1 and <= 60 && (TlsEnabled ? Name(TlsServerName, 253) : environment is "Development" or "Testing");
    public static RabbitMqOptions Read(IConfiguration config)
    {
        try
        {
            return config.GetSection("RabbitMQ").Get<RabbitMqOptions>() ?? new();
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
