using System.Text.Json;
using BizConnect.CompanyMembership.Infrastructure.Messaging;
using BizConnect.Messaging;
using BizConnect.Tenancy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Infrastructure;

public sealed class RabbitMqSharedTests
{
    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class InboxOptions : RabbitMqInboxOptionsBase
    {
        public InboxOptions() => ConnectionName = "billing-payment-service";
        public bool Valid(string environment) => InboxValid(environment);
        public static InboxOptions Read(IConfiguration configuration) => ReadSection<InboxOptions>(configuration);
    }

    private enum Sample
    {
        First = 7
    }

    private static RabbitMqOptions CompanyOptions(Action<RabbitMqOptions>? change = null)
    {
        var options = new RabbitMqOptions
        {
            Enabled = true,
            HostName = "rabbitmq",
            VirtualHost = "bizconnect",
            UserName = "company_user",
            Password = "secret-password",
            TlsEnabled = true,
            TlsServerName = "rabbitmq",
            BillingPublisherUser = "billing_user"
        };
        change?.Invoke(options);
        return options;
    }

    private static InboxOptions Inbox(Action<InboxOptions>? change = null)
    {
        var options = new InboxOptions
        {
            Enabled = true,
            HostName = "rabbitmq",
            VirtualHost = "bizconnect",
            UserName = "billing_user",
            Password = "secret-password",
            TlsEnabled = true,
            TlsServerName = "rabbitmq",
            InboxEnabled = true,
            InboxQueue = "billing.inbox.v1",
            InboxDeadLetterQueue = "billing.inbox.dlq.v1",
            Bindings =
            [
                new RabbitMqBinding { EventType = "billing.invoice.issued.v1", PayloadVersion = 1, ProducerService = "billing-payment-service", AuthenticatedUser = "billing_user" },
                new RabbitMqBinding { EventType = "billing.invoice.status_changed.v1", PayloadVersion = 1, ProducerService = "billing-payment-service", AuthenticatedUser = "billing_user" }
            ]
        };
        change?.Invoke(options);
        return options;
    }

    [Fact]
    public void CompanyOptions_ValidConfiguration_IsValidAndBuildsTheSharedFactory()
    {
        var options = CompanyOptions();

        Assert.True(options.Valid("Production"));
        Assert.Equal("company-membership-service", options.ConnectionName);
        var factory = options.Factory();
        Assert.Equal("rabbitmq", factory.HostName);
        Assert.Equal(5671, factory.Port);
        Assert.Equal("bizconnect", factory.VirtualHost);
        Assert.Equal("company_user", factory.UserName);
        Assert.Equal("secret-password", factory.Password);
        Assert.Equal("company-membership-service", factory.ClientProvidedName);
        Assert.True(factory.AutomaticRecoveryEnabled);
        Assert.True(factory.TopologyRecoveryEnabled);
        Assert.Equal(TimeSpan.FromSeconds(5), factory.NetworkRecoveryInterval);
        Assert.Equal(TimeSpan.FromSeconds(5), factory.RequestedHeartbeat);
        Assert.Equal(TimeSpan.FromSeconds(5), factory.RequestedConnectionTimeout);
        Assert.Equal(TimeSpan.FromSeconds(5), factory.ContinuationTimeout);
        Assert.Equal(TimeSpan.FromSeconds(5), factory.HandshakeContinuationTimeout);
        Assert.Equal(1, factory.ConsumerDispatchConcurrency);
        Assert.True(factory.Ssl.Enabled);
        Assert.Equal("rabbitmq", factory.Ssl.ServerName);
        Assert.Equal(System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13, factory.Ssl.Version);
        Assert.Equal(System.Net.Security.SslPolicyErrors.None, factory.Ssl.AcceptablePolicyErrors);
        Assert.True(factory.Ssl.CheckCertificateRevocation);
    }

    [Fact]
    public void DisabledBroker_IsInvalid()
    {
        Assert.False(CompanyOptions(options => options.Enabled = false).Valid("Production"));
    }

    [Fact]
    public void InvalidConnectionSettings_AreRejected()
    {
        var changes = new Action<RabbitMqOptions>[]
        {
            o => o.HostName = "",
            o => o.HostName = new string('a', 254),
            o => o.HostName = "rabbit\nmq",
            o => o.Port = 0,
            o => o.Port = 65536,
            o => o.VirtualHost = "",
            o => o.VirtualHost = new string('v', 201),
            o => o.UserName = "",
            o => o.UserName = "guest",
            o => o.UserName = new string('u', 101),
            o => o.Password = "",
            o => o.Password = new string('p', 1025),
            o => o.ConnectionName = "",
            o => o.ConnectionName = new string('c', 101),
            o => o.TimeoutSeconds = 0,
            o => o.TimeoutSeconds = 61,
            o => o.RecoverySeconds = 0,
            o => o.RecoverySeconds = 61
        };
        foreach (var change in changes)
            Assert.False(CompanyOptions(change).Valid("Production"), change.Method.ToString());
    }

    [Fact]
    public void TlsRules_AreEnforced()
    {
        Assert.False(CompanyOptions(o => o.TlsServerName = "").Valid("Production"));
        Assert.False(CompanyOptions(o => o.TlsServerName = new string('s', 254)).Valid("Production"));
        Assert.False(CompanyOptions(o => o.TlsEnabled = false).Valid("Production"));
        Assert.False(CompanyOptions(o => o.TlsEnabled = false).Valid("Staging"));
        Assert.True(CompanyOptions(o => o.TlsEnabled = false).Valid("Development"));
        Assert.True(CompanyOptions(o => o.TlsEnabled = false).Valid("Testing"));

        var factory = CompanyOptions(o => { o.TlsEnabled = false; o.TlsServerName = ""; }).Factory();
        Assert.False(factory.Ssl.Enabled);
        Assert.Equal("", factory.Ssl.ServerName);
    }

    [Fact]
    public void CompanySpecificRules_AreEnforced()
    {
        var changes = new Action<RabbitMqOptions>[]
        {
            o => o.BillingPublisherUser = "",
            o => o.BillingPublisherUser = "guest",
            o => o.Exchange = "other.events",
            o => o.DeadLetterExchange = "other.dlx",
            o => o.Queue = "other.queue",
            o => o.DeadLetterQueue = "other.dlq",
            o => o.Prefetch = 0,
            o => o.Prefetch = 33
        };
        foreach (var change in changes)
            Assert.False(CompanyOptions(change).Valid("Production"), change.Method.ToString());
        Assert.True(CompanyOptions(o => o.Prefetch = 32).Valid("Production"));
    }

    [Fact]
    public void Read_BindsTheRabbitMqSection_AndFailsClosedOnMalformedValues()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMQ:Enabled"] = "true",
            ["RabbitMQ:HostName"] = "rabbitmq",
            ["RabbitMQ:VirtualHost"] = "bizconnect",
            ["RabbitMQ:UserName"] = "company_user",
            ["RabbitMQ:Password"] = "secret-password",
            ["RabbitMQ:TlsServerName"] = "rabbitmq",
            ["RabbitMQ:BillingPublisherUser"] = "billing_user",
            ["RabbitMQ:Port"] = "5672",
            ["RabbitMQ:Prefetch"] = "8"
        }).Build();

        var options = RabbitMqOptions.Read(configuration);

        Assert.True(options.Valid("Production"));
        Assert.Equal(5672, options.Port);
        Assert.Equal(8, options.Prefetch);
        Assert.Equal("company-membership-service", options.ConnectionName);

        var malformed = RabbitMqOptions.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMQ:Enabled"] = "true",
            ["RabbitMQ:Port"] = "not-a-number"
        }).Build());
        Assert.True(malformed.Enabled);
        Assert.False(malformed.Valid("Production"));

        var missing = RabbitMqOptions.Read(new ConfigurationBuilder().Build());
        Assert.False(missing.Enabled);
        Assert.False(missing.Valid("Production"));
    }

    [Fact]
    public void InboxOptions_RequireQueuesAndBindingsOnlyWhenTheInboxIsEnabled()
    {
        Assert.True(Inbox().Valid("Production"));
        Assert.True(Inbox(o => { o.InboxEnabled = false; o.InboxQueue = ""; o.InboxDeadLetterQueue = ""; o.Bindings = []; }).Valid("Production"));

        var invalid = new Action<InboxOptions>[]
        {
            o => o.InboxQueue = "",
            o => o.InboxDeadLetterQueue = "",
            o => o.InboxDeadLetterQueue = o.InboxQueue,
            o => o.Bindings = [],
            o => o.Bindings = [.. Enumerable.Range(0, 21).Select(i => new RabbitMqBinding { EventType = $"event.{i}.v1", PayloadVersion = 1, ProducerService = "p", AuthenticatedUser = "u" })],
            o => o.Bindings[1].EventType = o.Bindings[0].EventType,
            o => o.Bindings[0].EventType = "billing.*.v1",
            o => o.Bindings[0].EventType = "billing.#",
            o => o.Bindings[0].EventType = new string('e', 151),
            o => o.Bindings[0].PayloadVersion = 0,
            o => o.Bindings[0].ProducerService = "",
            o => o.Bindings[0].AuthenticatedUser = "guest",
            o => o.Bindings[0].AuthenticatedUser = "",
            o => o.UserName = "guest",
            o => o.Enabled = false
        };
        foreach (var change in invalid)
            Assert.False(Inbox(change).Valid("Production"), change.Method.ToString());

        var twenty = Enumerable.Range(0, 20).Select(i => new RabbitMqBinding { EventType = $"event.{i}.v1", PayloadVersion = 1, ProducerService = "p", AuthenticatedUser = "u" }).ToArray();
        Assert.True(Inbox(o => o.Bindings = twenty).Valid("Production"));
    }

    [Fact]
    public void InboxOptions_Read_BindsSharedBindings()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMQ:Enabled"] = "true",
            ["RabbitMQ:HostName"] = "rabbitmq",
            ["RabbitMQ:VirtualHost"] = "bizconnect",
            ["RabbitMQ:UserName"] = "billing_user",
            ["RabbitMQ:Password"] = "secret-password",
            ["RabbitMQ:TlsServerName"] = "rabbitmq",
            ["RabbitMQ:InboxEnabled"] = "true",
            ["RabbitMQ:InboxQueue"] = "billing.inbox.v1",
            ["RabbitMQ:InboxDeadLetterQueue"] = "billing.inbox.dlq.v1",
            ["RabbitMQ:Bindings:0:EventType"] = "billing.invoice.issued.v1",
            ["RabbitMQ:Bindings:0:PayloadVersion"] = "1",
            ["RabbitMQ:Bindings:0:ProducerService"] = "billing-payment-service",
            ["RabbitMQ:Bindings:0:AuthenticatedUser"] = "billing_user"
        }).Build();

        var options = InboxOptions.Read(configuration);

        Assert.Single(options.Bindings);
        Assert.Equal("billing.invoice.issued.v1", options.Bindings[0].EventType);
        Assert.True(options.Valid("Production"));
        Assert.Equal("billing-payment-service", options.ConnectionName);
    }

    private static IConfiguration BrokerConfig(params (string Key, string? Value)[] overrides)
    {
        var values = new Dictionary<string, string?>
        {
            ["RabbitMQ:HostName"] = "rabbitmq",
            ["RabbitMQ:VirtualHost"] = "bizconnect",
            ["RabbitMQ:UserName"] = "notification_user",
            ["RabbitMQ:Password"] = "secret-password",
            ["RabbitMQ:TlsServerName"] = "rabbitmq"
        };
        foreach (var (key, value) in overrides) values[key] = value;
        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void NotificationBrokerFactory_UsesStrictTlsDefaults()
    {
        var factory = RabbitMqNotificationBroker.Factory(BrokerConfig(), new FakeEnvironment("Production"), "notification-service");

        Assert.Equal("rabbitmq", factory.HostName);
        Assert.Equal(5671, factory.Port);
        Assert.Equal("bizconnect", factory.VirtualHost);
        Assert.Equal("notification_user", factory.UserName);
        Assert.Equal("secret-password", factory.Password);
        Assert.Equal("notification-service", factory.ClientProvidedName);
        Assert.False(factory.AutomaticRecoveryEnabled);
        Assert.Equal(TimeSpan.FromSeconds(5), factory.RequestedConnectionTimeout);
        Assert.Equal(TimeSpan.FromSeconds(5), factory.ContinuationTimeout);
        Assert.Equal(TimeSpan.FromSeconds(10), factory.RequestedHeartbeat);
        Assert.True(factory.Ssl.Enabled);
        Assert.Equal("rabbitmq", factory.Ssl.ServerName);
        Assert.Equal(System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13, factory.Ssl.Version);
    }

    [Fact]
    public void NotificationBrokerFactory_WithoutTls_DefaultsTo5672AndOnlyAllowsDevelopmentOrTesting()
    {
        var configuration = BrokerConfig(("RabbitMQ:TlsEnabled", "false"));

        var development = RabbitMqNotificationBroker.Factory(configuration, new FakeEnvironment("Development"), "company-membership-service");
        Assert.Equal(5672, development.Port);
        Assert.Equal("company-membership-service", development.ClientProvidedName);
        Assert.False(development.Ssl?.Enabled ?? false);
        Assert.Equal(5672, RabbitMqNotificationBroker.Factory(configuration, new FakeEnvironment("Testing"), "company-membership-service").Port);

        foreach (var environment in new[] { "Production", "Staging" })
        {
            var error = Assert.Throws<InvalidOperationException>(() => RabbitMqNotificationBroker.Factory(configuration, new FakeEnvironment(environment), "company-membership-service"));
            Assert.Equal("NOTIFICATION_BROKER_NOT_CONFIGURED", error.Message);
        }
    }

    [Fact]
    public void NotificationBrokerFactory_UsesTheConfiguredPort()
    {
        var factory = RabbitMqNotificationBroker.Factory(BrokerConfig(("RabbitMQ:Port", "5673")), new FakeEnvironment("Production"), "notification-service");

        Assert.Equal(5673, factory.Port);
    }

    [Fact]
    public void NotificationBrokerFactory_RejectsMissingOrUnsafeConfiguration()
    {
        var invalid = new (string Key, string? Value)[]
        {
            ("RabbitMQ:HostName", null),
            ("RabbitMQ:HostName", " "),
            ("RabbitMQ:VirtualHost", null),
            ("RabbitMQ:UserName", null),
            ("RabbitMQ:UserName", "guest"),
            ("RabbitMQ:Password", null),
            ("RabbitMQ:Password", " "),
            ("RabbitMQ:TlsServerName", null)
        };
        foreach (var (key, value) in invalid)
        {
            var error = Assert.Throws<InvalidOperationException>(() => RabbitMqNotificationBroker.Factory(BrokerConfig((key, value)), new FakeEnvironment("Production"), "notification-service"));
            Assert.Equal("NOTIFICATION_BROKER_NOT_CONFIGURED", error.Message);
        }
    }

    private static IConfiguration PublisherConfig(bool enabled) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["NotificationBroker:Enabled"] = enabled ? "true" : "false",
        ["RabbitMQ:HostName"] = "rabbitmq",
        ["RabbitMQ:VirtualHost"] = "bizconnect",
        ["RabbitMQ:UserName"] = "company_user",
        ["RabbitMQ:Password"] = "secret-password",
        ["RabbitMQ:TlsServerName"] = "rabbitmq"
    }).Build();

    [Fact]
    public async Task NotificationPublisher_IsDisabledByDefaultAndDoesNotPublish()
    {
        await using var publisher = new RabbitMqNotificationPublisher(PublisherConfig(false), new FakeEnvironment("Production"), "company-membership-service", () => new InvalidOperationException("unavailable"));

        Assert.False(publisher.Enabled);
        Assert.False(await publisher.TryPublishAsync(Guid.NewGuid(), Guid.NewGuid(), "IN_APP", new { }, default));
    }

    [Fact]
    public async Task NotificationPublisher_RejectsTenantMismatchAndInvalidMessagesBeforeConnecting()
    {
        await using var publisher = new RabbitMqNotificationPublisher(PublisherConfig(true), new FakeEnvironment("Production"), "company-membership-service", () => new InvalidOperationException("unavailable"));

        var current = Guid.NewGuid();
        using (TenantData.ForTenant(current))
        {
            var mismatch = await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.TryPublishAsync(Guid.NewGuid(), Guid.NewGuid(), "IN_APP", new { }, default));
            Assert.Equal("NOTIFICATION_BROKER_TENANT_MISMATCH", mismatch.Message);
        }

        using (TenantData.ForSystem())
        {
            var emptyEvent = await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.TryPublishAsync(Guid.Empty, Guid.NewGuid(), "IN_APP", new { }, default));
            Assert.Equal("NOTIFICATION_BROKER_INVALID_MESSAGE", emptyEvent.Message);
            var unknownKind = await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.TryPublishAsync(Guid.NewGuid(), Guid.NewGuid(), "OTHER", new { }, default));
            Assert.Equal("NOTIFICATION_BROKER_INVALID_MESSAGE", unknownKind.Message);
            var emptyTenant = await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.TryPublishAsync(Guid.NewGuid(), Guid.Empty, "IN_APP", new { }, default));
            Assert.Equal("NOTIFICATION_BROKER_INVALID_MESSAGE", emptyTenant.Message);
            var oversized = await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.TryPublishAsync(Guid.NewGuid(), Guid.NewGuid(), "IN_APP", new { data = new string('a', 70000) }, default));
            Assert.Equal("NOTIFICATION_BROKER_INVALID_MESSAGE", oversized.Message);
        }
    }

    [Fact]
    public void NotificationPublisher_SerializesTheEnvelopeShapeWithOptionalStringEnums()
    {
        var eventId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var plain = RabbitMqNotificationPublisher.SerializeEnvelope(eventId, tenantId, "IN_APP", new { mode = Sample.First, count = 2 }, "company-membership-service", stringEnums: false);
        using (var document = JsonDocument.Parse(plain))
        {
            var root = document.RootElement;
            Assert.Equal(["version", "producer", "eventId", "tenantId", "kind", "payload"], root.EnumerateObject().Select(p => p.Name).ToArray());
            Assert.Equal(1, root.GetProperty("version").GetInt32());
            Assert.Equal("company-membership-service", root.GetProperty("producer").GetString());
            Assert.Equal(eventId, root.GetProperty("eventId").GetGuid());
            Assert.Equal(tenantId, root.GetProperty("tenantId").GetGuid());
            Assert.Equal("IN_APP", root.GetProperty("kind").GetString());
            Assert.Equal(7, root.GetProperty("payload").GetProperty("mode").GetInt32());
            Assert.Equal(2, root.GetProperty("payload").GetProperty("count").GetInt32());
        }

        var withStringEnums = RabbitMqNotificationPublisher.SerializeEnvelope(eventId, tenantId, "COMPANY_EMAIL", new { mode = Sample.First }, "community-event-service", stringEnums: true);
        using (var document = JsonDocument.Parse(withStringEnums))
        {
            var root = document.RootElement;
            Assert.Equal("community-event-service", root.GetProperty("producer").GetString());
            Assert.Equal("First", root.GetProperty("payload").GetProperty("mode").GetString());
        }
    }

    [Fact]
    public async Task CompanyNotificationPublisher_UsesTheSharedPublisher()
    {
        await using var company = new NotificationBrokerPublisher(PublisherConfig(false), new FakeEnvironment("Production"));

        Assert.False(company.Enabled);
        Assert.False(await company.TryPublishAsync(Guid.NewGuid(), Guid.NewGuid(), "IN_APP", new { }, default));
        var factory = NotificationBrokerPublisher.Factory(BrokerConfig(), new FakeEnvironment("Production"), "company-membership-service");
        Assert.Equal("company-membership-service", factory.ClientProvidedName);
    }
}
