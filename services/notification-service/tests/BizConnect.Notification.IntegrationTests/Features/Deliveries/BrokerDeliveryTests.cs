using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Application.Features.MobilePush.Commands.DispatchMobilePush;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Messaging;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Notification.Infrastructure.Persistence.Seeding;
using BizConnect.Notification.Infrastructure.Persistence.Stores;
using BizConnect.Notification.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Xunit;

namespace BizConnect.Notification.IntegrationTests.Features.Deliveries;

[Collection(TestCollection.Name)]
public sealed class BrokerDeliveryTests : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    private IntegrationWebApplicationFactory factory = null!;
    private HttpClient client = null!;
    public BrokerDeliveryTests(PostgreSqlFixture fixture) => this.fixture = fixture;
    public async Task InitializeAsync()
    {
        await fixture.ResetAsync(); factory = new(fixture); client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "integration-account");
        using var scope = factory.Services.CreateScope(); await scope.ServiceProvider.GetRequiredService<NotificationSeedService>().SeedAsync();
        await UntilAsync(async () => {
            await using var connection = await ConnectAsync("notification-integration"); await using var channel = await connection.CreateChannelAsync();
            try { return (await channel.QueueDeclarePassiveAsync(NotificationBrokerWorker.Queue)).ConsumerCount == 1; } catch { return false; }
        });
        await using var broker = await ConnectAsync("notification-integration"); await using var channel = await broker.CreateChannelAsync();
        await channel.QueuePurgeAsync(NotificationBrokerWorker.Queue); await channel.QueuePurgeAsync(NotificationBrokerWorker.DeadLetterQueue);
    }
    public async Task DisposeAsync() { client.Dispose(); await factory.DisposeAsync(); }
    private Task<IConnection> ConnectAsync(string user) => new ConnectionFactory { HostName = fixture.Broker.Hostname,
        Port = fixture.Broker.GetMappedPublicPort(5672), UserName = user, Password = "integration-only", VirtualHost = "/" }.CreateConnectionAsync();
    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        while (DateTimeOffset.UtcNow < deadline) { if (await condition()) return; await Task.Delay(100); }
        Assert.Fail("The isolated broker/storage did not reach the expected state within 30 seconds.");
    }
    private async Task<Guid> TenantAsync()
    { var tenant = Guid.NewGuid(); using var scope = factory.Services.CreateScope(); await scope.ServiceProvider.GetRequiredService<TenantSchemaProvisioner>().EnsureAsync(tenant, CancellationToken.None); return tenant; }
    private async Task<T> ReadAsync<T>(Guid? tenant, Func<NotificationDbContext, Task<T>> query)
    { using var data = tenant is { } id ? TenantData.ForTenant(id) : TenantData.ForSystem(); using var scope = factory.Services.CreateScope(); return await query(scope.ServiceProvider.GetRequiredService<NotificationDbContext>()); }
    private async Task PublishAsync(Guid? tenant, Guid eventId, object payload, string kind = "IN_APP", string producer = "community-event-service")
    {
        var user = producer == "community-event-service" ? "community-integration" : "company-integration";
        await using var connection = await ConnectAsync(user); await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true));
        var properties = new BasicProperties { Persistent = true, UserId = user, AppId = producer,
            MessageId = eventId.ToString("D"), ContentType = "application/json", Type = kind };
        var body = JsonSerializer.SerializeToUtf8Bytes(new { version = 1, producer, eventId, tenantId = tenant, kind, payload }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await channel.BasicPublishAsync("bizconnect.events.v1", $"notification.{producer}.{kind.ToLowerInvariant()}.v1", true, properties, body);
    }
    private InAppNotificationRequest Notice(Guid tenant, params Guid[] accounts) => new(Guid.NewGuid(), "ASSOCIATION_NOTICE", tenant, "Selected notice", "Only selected members", "NOTICE", Guid.NewGuid(), accounts);
    private Task WaitNoticeAsync(Guid? tenant, Guid eventId) => UntilAsync(() => ReadAsync(tenant, db => db.Notifications.AnyAsync(n => n.SourceEventId == eventId)));
    private async Task BarrierAsync(Guid tenant)
    { var marker = Notice(tenant, Guid.NewGuid()); await PublishAsync(tenant, marker.EventId, marker); await WaitNoticeAsync(tenant, marker.EventId); }
    private async Task SeedDeviceAsync(Guid account, DevicePlatform platform = DevicePlatform.ANDROID)
    {
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var token = "integration-device-" + Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        db.DeviceTokens.Add(new DeviceToken { DeviceTokenId = Guid.NewGuid(), AccountId = account, Platform = platform,
            TokenCiphertext = scope.ServiceProvider.GetRequiredService<PushTokenProtection>().Protect(token), TokenHash = SHA256.HashData(Encoding.UTF8.GetBytes(token)), CreatedAt = now, LastSeenAt = now });
        await db.SaveChangesAsync();
    }
    [Fact]
    public async Task ConsumedNotice_CreatesOnlySelectedRecipientsAndEligibleAndroidPushJob()
    {
        var tenant = await TenantAsync(); var other = Guid.NewGuid(); var outsider = Guid.NewGuid();
        await SeedDeviceAsync(factory.External.Account); await SeedDeviceAsync(other, DevicePlatform.IOS); await SeedDeviceAsync(outsider);
        var input = Notice(tenant, factory.External.Account, other); await PublishAsync(tenant, input.EventId, input); await WaitNoticeAsync(tenant, input.EventId);
        var rows = await ReadAsync(tenant, db => db.NotificationRecipients.ToListAsync());
        Assert.Equal(new[] { factory.External.Account, other }.Order(), rows.Select(r => r.AccountId).Order());
        Assert.All(rows, r => Assert.Equal(RecipientStatus.UNREAD, r.InAppStatus));
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var job = Assert.Single(await db.OutboxMessages.ToListAsync()); Assert.Equal(FcmOptions.EventType, job.EventType);
        Assert.Equal(rows.Single(r => r.AccountId == factory.External.Account).NotificationRecipientId, job.Payload.RootElement.GetProperty("recipientId").GetGuid());
        Assert.Equal(tenant, job.Payload.RootElement.GetProperty("tenantId").GetGuid());
        Assert.Empty(factory.External.Emails);
    }
    [Fact]
    public async Task AssociationPushJob_DeliversItsStoredRecipientAndCommunityChannel()
    {
        var tenant = await TenantAsync(); await SeedDeviceAsync(factory.External.Account);
        var input = Notice(tenant, factory.External.Account); await PublishAsync(tenant, input.EventId, input); await WaitNoticeAsync(tenant, input.EventId);
        var rows = await ReadAsync(tenant, db => db.NotificationRecipients.ToListAsync());
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        Assert.True(await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DispatchMobilePushCommand()));
        db.ChangeTracker.Clear(); var outcome = await db.OutboxMessages.SingleAsync();
        Assert.Equal(OutboxStatus.PUBLISHED, outcome.Status); Assert.Null(outcome.LastError);
        var sent = Assert.Single(factory.External.Pushes); Assert.Equal(rows.Single(r => r.AccountId == factory.External.Account).NotificationRecipientId, sent.Recipient);
        Assert.Equal(input.Title, sent.Content.Title); Assert.Equal(input.Body, sent.Content.Body); Assert.Equal("bizconnect_community", sent.Content.ChannelId);
        Assert.Empty(factory.External.Emails);
    }
    [Fact]
    public async Task PushJobsForDifferentTenants_UseTheirOwnRecipientsAndRestoreScope()
    {
        var a = await TenantAsync(); var b = await TenantAsync(); await SeedDeviceAsync(factory.External.Account);
        var first = Notice(a, factory.External.Account) with { Title = "Tenant A notice", Body = "Tenant A body" };
        var second = Notice(b, factory.External.Account) with { Title = "Tenant B notice", Body = "Tenant B body" };
        await PublishAsync(a, first.EventId, first); await WaitNoticeAsync(a, first.EventId);
        await PublishAsync(b, second.EventId, second); await WaitNoticeAsync(b, second.EventId);
        var recipientA = Assert.Single(await ReadAsync(a, db => db.NotificationRecipients.ToListAsync())).NotificationRecipientId;
        var recipientB = Assert.Single(await ReadAsync(b, db => db.NotificationRecipients.ToListAsync())).NotificationRecipientId;
        // Reuse the same scoped queue/DbContext for both jobs; their tenant differs from the caller's scope.
        using var caller = TenantData.ForTenant(a); using var scope = factory.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        Assert.True(await sender.Send(new DispatchMobilePushCommand())); Assert.Equal(a, TenantData.Current.TenantId);
        Assert.True(await sender.Send(new DispatchMobilePushCommand())); Assert.Equal(a, TenantData.Current.TenantId);
        Assert.False(await sender.Send(new DispatchMobilePushCommand()));
        Assert.Equal(2, factory.External.Pushes.Count);
        var sentA = Assert.Single(factory.External.Pushes, x => x.Recipient == recipientA);
        var sentB = Assert.Single(factory.External.Pushes, x => x.Recipient == recipientB);
        Assert.Equal(first.Title, sentA.Content.Title); Assert.Equal(first.Body, sentA.Content.Body);
        Assert.Equal(second.Title, sentB.Content.Title); Assert.Equal(second.Body, sentB.Content.Body);
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>(); db.ChangeTracker.Clear();
        Assert.All(await db.OutboxMessages.ToListAsync(), x => { Assert.Equal(OutboxStatus.PUBLISHED, x.Status); Assert.Null(x.LastError); });
    }
    [Fact, Trait("Flow", "MF02")]
    public async Task LegacyPushJobWithoutTenant_UsesPublicRecipient()
    {
        await SeedDeviceAsync(factory.External.Account);
        var input = new InAppNotificationRequest(Guid.NewGuid(), "COMPANY_STATUS_CHANGED", null,
            "Company status", "Your company is active", "COMPANY", Guid.NewGuid(), [factory.External.Account]);
        await PublishAsync(null, input.EventId, input, producer: "company-membership-service"); await WaitNoticeAsync(null, input.EventId);
        using var data = TenantData.ForSystem(); using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var recipient = await db.NotificationRecipients.SingleAsync(); var job = await db.OutboxMessages.SingleAsync();
        // Older persisted payloads omit tenantId entirely rather than writing it as null.
        var payload = job.Payload.RootElement;
        job.Payload = JsonDocument.Parse(JsonSerializer.Serialize(new {
            recipientId = payload.GetProperty("recipientId").GetGuid(), deviceId = payload.GetProperty("deviceId").GetGuid(),
            projectId = payload.GetProperty("projectId").GetString() }));
        await db.SaveChangesAsync();
        Assert.True(await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DispatchMobilePushCommand()));
        var sent = Assert.Single(factory.External.Pushes); Assert.Equal(recipient.NotificationRecipientId, sent.Recipient);
        Assert.Equal(input.Title, sent.Content.Title); Assert.Equal("bizconnect_activity", sent.Content.ChannelId);
        Assert.True(TenantData.Current.System); db.ChangeTracker.Clear();
        var completed = await db.OutboxMessages.SingleAsync(); Assert.Equal(OutboxStatus.PUBLISHED, completed.Status); Assert.Null(completed.LastError);
    }
    [Fact]
    public async Task RedeliveredNotice_IsStoredAndPublishedOnce()
    {
        var tenant = await TenantAsync(); await SeedDeviceAsync(factory.External.Account);
        var input = Notice(tenant, factory.External.Account); await PublishAsync(tenant, input.EventId, input); await WaitNoticeAsync(tenant, input.EventId);
        await PublishAsync(tenant, input.EventId, input); await BarrierAsync(tenant);
        Assert.Equal(1, await ReadAsync(tenant, db => db.Notifications.CountAsync(x => x.SourceEventId == input.EventId)));
        Assert.Equal(1, await ReadAsync(tenant, db => db.NotificationRecipients.CountAsync(x => x.AccountId == factory.External.Account)));
        using var scope = factory.Services.CreateScope(); Assert.Single(await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().OutboxMessages.ToListAsync());
        Assert.Single(factory.External.Realtime, x => x.AccountId == factory.External.Account);
    }
    [Fact, Trait("Flow", "MF02")]
    public async Task ConsumedMembershipEmail_UsesEmailChannelAndDoesNotResendOnReplay()
    {
        var tenant = await TenantAsync(); var eventId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>(); var now = DateTimeOffset.UtcNow;
            db.EmailConfigurations.Add(new EmailConfiguration { EmailConfigurationId = Guid.NewGuid(), SmtpHost = "smtp.integration.test", SmtpPort = 587,
                SecurityMode = SmtpSecurityMode.STARTTLS, AuthType = EmailAuthType.NONE, FromEmail = "sender@integration.test", FromDisplayName = "Integration",
                Status = CatalogStatus.ACTIVE, IsDefault = true, CreatedByAccountId = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now }); await db.SaveChangesAsync();
        }
        var input = new InternalEmailDelivery { RequestId = eventId, TemplateCode = "MEMBERSHIP_RENEWAL_REMINDER", RecipientAccountId = factory.External.Account,
            RecipientEmail = "recipient@integration.test", RecipientDisplayName = "Member", CorrelationId = Guid.NewGuid().ToString(),
            TemplateVariables = [new("displayName", "Member"), new("companyName", "Integration company"), new("expiresAt", "31/12/2026"), new("actionUrl", "https://integration.test/mobile-app-only")] };
        await PublishAsync(tenant, eventId, input, "COMPANY_EMAIL", "company-membership-service");
        await UntilAsync(() => ReadAsync(tenant, db => db.DeliveryAttempts.AnyAsync(x => x.Status == DeliveryStatus.SENT)));
        await PublishAsync(tenant, eventId, input, "COMPANY_EMAIL", "company-membership-service"); await BarrierAsync(tenant);
        var email = Assert.Single(factory.External.Emails); Assert.Equal(input.RecipientEmail, email.RecipientEmail); Assert.Contains("Integration company", email.HtmlBody);
        var attempts = await ReadAsync(tenant, db => db.DeliveryAttempts.ToListAsync()); Assert.Equal(NotificationChannel.EMAIL, Assert.Single(attempts).Channel);
        Assert.Empty(factory.External.Pushes);
    }
    [Fact]
    public async Task ProducerCannotPublishAnotherServicesTopic_PoisonEventGoesToDlq()
    {
        var tenant = await TenantAsync(); var input = Notice(tenant, factory.External.Account) with { TopicCode = "MEMBERSHIP_ACTIVATED" };
        await PublishAsync(tenant, input.EventId, input);
        await UntilAsync(async () => { await using var connection = await ConnectAsync("notification-integration"); await using var channel = await connection.CreateChannelAsync(); return (await channel.QueueDeclarePassiveAsync(NotificationBrokerWorker.DeadLetterQueue)).MessageCount > 0; });
        await using var conn = await ConnectAsync("notification-integration"); await using var ch = await conn.CreateChannelAsync();
        var rejected = await ch.BasicGetAsync(NotificationBrokerWorker.DeadLetterQueue, true); Assert.NotNull(rejected); Assert.Equal(input.EventId.ToString(), rejected.BasicProperties.MessageId);
        Assert.Equal(0, await ReadAsync(tenant, db => db.Notifications.CountAsync()));
    }
    [Fact]
    public async Task TwoAssociationSchemas_KeepTheirOwnNotificationRows()
    {
        var a = await TenantAsync(); var b = await TenantAsync(); var first = Notice(a, factory.External.Account); var second = Notice(b, Guid.NewGuid());
        await PublishAsync(a, first.EventId, first); await PublishAsync(b, second.EventId, second); await WaitNoticeAsync(a, first.EventId); await WaitNoticeAsync(b, second.EventId);
        Assert.Equal(a, Assert.Single(await ReadAsync(a, db => db.Notifications.ToListAsync())).TenantId);
        Assert.Equal(b, Assert.Single(await ReadAsync(b, db => db.Notifications.ToListAsync())).TenantId);
        Assert.Equal(0, await ReadAsync(b, db => db.Notifications.CountAsync(n => n.SourceEventId == first.EventId)));
    }
    [Fact]
    public async Task AccountInbox_DoesNotExposeAnotherAccountsAssociationNotification()
    {
        var tenant = await TenantAsync(); var input = Notice(tenant, Guid.NewGuid()); await PublishAsync(tenant, input.EventId, input); await WaitNoticeAsync(tenant, input.EventId);
        var recipient = Assert.Single(await ReadAsync(tenant, db => db.NotificationRecipients.ToListAsync()));
        using var response = await client.GetAsync($"/api/notifications/me/{recipient.NotificationRecipientId}"); Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var inbox = await client.GetFromJsonAsync<InAppNotificationPage>("/api/notifications/me"); Assert.NotNull(inbox); Assert.Empty(inbox.Items);
    }
}
