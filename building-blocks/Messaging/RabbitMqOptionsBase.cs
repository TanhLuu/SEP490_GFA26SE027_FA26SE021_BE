using System.Net.Security;
using System.Security.Authentication;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace BizConnect.Messaging;

/// <summary>Common RabbitMQ connection configuration, validation and connection factory shared by the services that
/// publish to or consume from the event broker. Each service keeps its own configuration section binding
/// (<c>RabbitMQ</c>) and service-specific rules; this base holds only the shared properties and rules. Secrets are
/// externally injected: never serialize or log an instance.</summary>
public abstract class RabbitMqOptionsBase
{
    public bool Enabled { get; set; }
    public string HostName { get; set; } = "";
    public int Port { get; set; } = 5671;
    public string VirtualHost { get; set; } = "";
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public bool TlsEnabled { get; set; } = true;
    public string TlsServerName { get; set; } = "";
    public string ConnectionName { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 5;
    public int RecoverySeconds { get; set; } = 5;

    private bool parseValid = true;

    /// <summary>A configured name: non-empty, no control characters, at most <paramref name="max"/> characters.</summary>
    protected static bool ValidName(string? value, int max) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl);

    /// <summary>Connection-level rules: section parsed, broker enabled, host/port/virtual host/user/password/client
    /// name/timeouts valid, a non-guest user, TLS server name present when TLS is enabled, and TLS required outside
    /// Development/Testing.</summary>
    protected bool ConnectionValid(string environment) =>
        parseValid && Enabled && ValidName(HostName, 253) && Port is > 0 and <= 65535 && ValidName(VirtualHost, 200) &&
        ValidName(UserName, 100) && ValidName(Password, 1024) && UserName != "guest" && ValidName(ConnectionName, 100) &&
        TimeoutSeconds is >= 1 and <= 60 && RecoverySeconds is >= 1 and <= 60 &&
        (TlsEnabled ? ValidName(TlsServerName, 253) : environment is "Development" or "Testing");

    /// <summary>Reads the <c>RabbitMQ</c> section into <typeparamref name="T"/>. A malformed section is reported as
    /// enabled with invalid content so callers fail closed instead of silently disabling the broker.</summary>
    protected static T ReadSection<T>(IConfiguration configuration) where T : RabbitMqOptionsBase, new()
    {
        try
        {
            return configuration.GetSection("RabbitMQ").Get<T>() ?? new T();
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            var options = new T { Enabled = true };
            options.parseValid = false;
            return options;
        }
    }

    /// <summary>The shared connection factory: automatic topology recovery, strict TLS (TLS 1.2/1.3, full certificate
    /// validation with revocation check) and single-consumer dispatch.</summary>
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

/// <summary>Inbox options shared by the services that consume bound queues (billing-payment, platform-tenant).</summary>
public abstract class RabbitMqInboxOptionsBase : RabbitMqOptionsBase
{
    public bool InboxEnabled { get; set; }
    public string InboxQueue { get; set; } = "";
    public string InboxDeadLetterQueue { get; set; } = "";
    public RabbitMqBinding[] Bindings { get; set; } = [];

    /// <summary>Connection rules plus, when the inbox is enabled: inbox and dead-letter queue names (distinct),
    /// 1..20 bindings with distinct event types without wildcards, positive payload version, producer name and a
    /// non-guest authenticated publisher per binding.</summary>
    protected bool InboxValid(string environment) =>
        ConnectionValid(environment) &&
        (!InboxEnabled || (ValidName(InboxQueue, 200) && ValidName(InboxDeadLetterQueue, 200) && InboxQueue != InboxDeadLetterQueue &&
            Bindings.Length is > 0 and <= 20 &&
            Bindings.All(b => ValidName(b.EventType, 150) && !b.EventType.Contains('*') && !b.EventType.Contains('#') &&
                b.PayloadVersion > 0 && ValidName(b.ProducerService, 100) && ValidName(b.AuthenticatedUser, 100) && b.AuthenticatedUser != "guest") &&
            Bindings.Select(b => b.EventType).Distinct(StringComparer.Ordinal).Count() == Bindings.Length));
}
