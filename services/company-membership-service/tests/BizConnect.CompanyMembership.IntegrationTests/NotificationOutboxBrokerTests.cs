using System.Diagnostics;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Delivery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class NotificationOutboxBrokerTests(PostgreSqlFixture fixture)
{
    public sealed class IsolatedBrokerFactAttribute : FactAttribute
    {
        public IsolatedBrokerFactAttribute()
        {
            if (System.Environment.GetEnvironmentVariable("N8_TEST_ISOLATED") != "true")
                Skip = "Requires the authorized disposable RabbitMQ fixture; run deploy/ci/run_notification_broker_tests.py --authorized.";
        }
    }
    private static string Env(string name) => System.Environment.GetEnvironmentVariable("N8_TEST_" + name)
        ?? throw new InvalidOperationException("Isolated broker fixture required.");
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    { public DateTimeOffset Now = now; public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "outbox-component";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class Owners(Guid company, Guid account) : ICompanyOwnerLookup
    {
        public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> companies, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>([new(company, account, "outbox@example.test", "Kiểm thử")]);
    }
    private sealed class NoHttp : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Calls++; throw new InvalidOperationException("Broker delivery must not fall back to HTTP."); }
    }

    [IsolatedBrokerFact]
    public async Task Broker_outage_keeps_outbox_retryable_beyond_normal_limit_and_recovery_confirms_original_event()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var clock = new Clock(DateTimeOffset.UtcNow); var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var member = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        db.Companies.Add(new Company { CompanyId = company, TaxId = "9999700023", LegalName = "Doanh nghiệp test outbox",
            DisplayName = "Test outbox", Status = CompanyStatus.ACTIVE, CreatedAt = clock.Now, UpdatedAt = clock.Now });
        db.Memberships.Add(new Membership { MembershipId = member, TenantId = tenant, CompanyId = company, Status = MembershipStatus.ACTIVE,
            StartsAt = clock.Now, EndsAt = clock.Now.AddDays(30), ActivatedAt = clock.Now, SourceType = MembershipSourceType.APPLICATION,
            CreatedAt = clock.Now, UpdatedAt = clock.Now });
        db.OutboxMessages.Add(new OutboxMessage { EventId = eventId, EventType = MembershipNotifications.Created, AggregateType = "Membership",
            AggregateId = member, PayloadVersion = 1, Payload = JsonSerializer.Serialize(new { membershipId = member, tenantId = tenant, companyId = company }),
            OccurredAt = clock.Now, Status = OutboxStatus.PENDING, RetryCount = 9 });
        await db.SaveChangesAsync();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["NotificationBroker:Enabled"] = "true", ["RabbitMQ:HostName"] = "127.0.0.1", ["RabbitMQ:Port"] = Env("PORT"),
            ["RabbitMQ:VirtualHost"] = "bizconnect", ["RabbitMQ:UserName"] = Env("COMPANY_USER"),
            ["RabbitMQ:Password"] = Env("COMPANY_PASSWORD"), ["RabbitMQ:TlsEnabled"] = "false" }).Build();
        var environment = new TestEnvironment(); var queue = "n8.outbox.component." + Guid.NewGuid().ToString("N");
        await using (var initial = await NotificationBrokerPublisher.Factory(config, environment, "outbox-test").CreateConnectionAsync())
        await using (var channel = await initial.CreateChannelAsync())
        {
            await channel.ExchangeDeclareAsync("bizconnect.events.v1", ExchangeType.Topic, true, false);
            await channel.QueueDeclareAsync(queue, true, false, false);
            await channel.QueueBindAsync(queue, "bizconnect.events.v1", "notification.company-membership-service.in_app.v1");
        }
        using var http = new NoHttp();
        await using var publisher = new NotificationBrokerPublisher(config, environment);
        using var sender = new NotificationMembershipEventsClient(new HttpClient(http), config, environment, publisher);
        var dispatcher = new MembershipNotificationDispatcher(db, new Owners(company, Guid.NewGuid()), sender, clock);
        await BrokerCommand("stop");
        Assert.True(await dispatcher.DispatchOneAsync(default));
        var failed = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.EventId == eventId);
        Assert.Equal(OutboxStatus.FAILED, failed.Status); Assert.Equal(10, failed.RetryCount);
        Assert.Null(failed.PublishedAt); Assert.NotNull(failed.NextAttemptAt); Assert.Equal("NOTIFICATION_BROKER_UNAVAILABLE", failed.LastError);
        await BrokerCommand("start");
        IConnection? recovered = null;
        for (var i = 0; i < 60 && recovered is null; i++)
        {
            try { recovered = await NotificationBrokerPublisher.Factory(config, environment, "outbox-test").CreateConnectionAsync(); }
            catch { await Task.Delay(500); }
        }
        Assert.NotNull(recovered);
        await using var ready = recovered;
        clock.Now = failed.NextAttemptAt!.Value.AddSeconds(1);
        Assert.True(await dispatcher.DispatchOneAsync(default));
        var published = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.EventId == eventId);
        Assert.Equal(OutboxStatus.PUBLISHED, published.Status); Assert.NotNull(published.PublishedAt); Assert.Null(published.NextAttemptAt);
        Assert.Equal(0, http.Calls);
        await using var received = await ready.CreateChannelAsync();
        var delivery = await received.BasicGetAsync(queue, true);
        Assert.NotNull(delivery);
        using var envelope = JsonDocument.Parse(delivery.Body);
        Assert.Equal(eventId, envelope.RootElement.GetProperty("eventId").GetGuid());
        Assert.Equal(tenant, envelope.RootElement.GetProperty("tenantId").GetGuid());
        Assert.Null(await received.BasicGetAsync(queue, true));
    }

    private static async Task BrokerCommand(string action)
    {
        var container = Env("BROKER_CONTAINER");
        Assert.Matches("^bizconnect-g4-notification-tests-[a-f0-9]{32}$", container);
        Assert.Equal("codex-g4-notification-tests", (await Docker("inspect", "--format", "{{index .Config.Labels \"bizconnect.purpose\"}}", container)).Trim());
        await Docker(action, container);
    }
    private static async Task<string> Docker(params string[] args)
    {
        var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(); await error; Assert.Equal(0, process.ExitCode); return await output;
    }
}
