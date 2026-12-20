using System.Collections.Concurrent;
using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Infrastructure.Messaging;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace BizConnect.Notification.IntegrationTests.Fixtures;

public sealed class TestBoundaries : ITrustedNotificationIdentity, IEmailTransport, IMobilePushTransport,
    IFcmRuntimeConfigurationSource, IInAppNotificationPublisher
{
    public Task InboxChangedAsync(Guid accountId, CancellationToken ct) => Task.CompletedTask;
    public Guid Account { get; set; } = Guid.NewGuid();
    public ConcurrentQueue<TransientEmail> Emails { get; } = new();
    public ConcurrentQueue<(Guid Recipient, PushContent Content)> Pushes { get; } = new();
    public ConcurrentQueue<CreatedInAppNotification> Realtime { get; } = new();
    public Task<ClaimsPrincipal?> Verify(HttpRequest request, CancellationToken ct) => Task.FromResult<ClaimsPrincipal?>(
        request.Headers.Authorization == "Bearer integration-account" ? new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, Account.ToString())], NotificationAuthentication.SchemeName)) : null);
    public Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct) => Task.FromResult(new EmailTransportResult(TransportCategory.Success));
    public Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct)
    { Emails.Enqueue(message); return Task.FromResult(new EmailTransportResult(TransportCategory.Success)); }
    public Task<PushSendResult> SendAsync(string token, Guid recipientId, PushContent content, TimeSpan lifetime, CancellationToken ct)
    { Pushes.Enqueue((recipientId, content)); return Task.FromResult(new PushSendResult(PushSendStatus.Sent)); }
    public Task<FcmState> GetStateAsync(CancellationToken ct) => Task.FromResult(new FcmState(true, "integration-project"));
    public Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct) => Task.FromResult(new FcmRuntimeConfiguration(true, "integration-project", "integration", null));
    public Task PublishAsync(IReadOnlyList<CreatedInAppNotification> created, CancellationToken ct)
    { foreach (var item in created) Realtime.Enqueue(item); return Task.CompletedTask; }
}

public sealed class IntegrationWebApplicationFactory(PostgreSqlFixture fixture) : WebApplicationFactory<Program>
{
    public TestBoundaries External { get; } = new();
    /// <summary>Stands in for Platform &amp; Tenant's machine signing key.</summary>
    public static readonly System.Security.Cryptography.RSA PlatformKey = System.Security.Cryptography.RSA.Create(2048);
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("PlatformServiceAuthentication:Issuer", "integration-platform");
        builder.UseSetting("PlatformServiceAuthentication:KeyId", "integration-platform-kid");
        builder.UseSetting("PlatformServiceAuthentication:PublicKeyPem", PlatformKey.ExportSubjectPublicKeyInfoPem());
        builder.UseEnvironment("Testing"); builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString);
        builder.UseSetting("Database:AutoMigrate", "true");
        foreach (var key in new[] { "Redis:Cache:Enabled", "Redis:Control:Enabled", "RabbitMQ:Enabled" }) builder.UseSetting(key, "false");
        builder.UseSetting("NotificationBroker:Enabled", "true");
        builder.UseSetting("RabbitMQ:HostName", fixture.Broker.Hostname); builder.UseSetting("RabbitMQ:Port", fixture.Broker.GetMappedPublicPort(5672).ToString());
        builder.UseSetting("RabbitMQ:UserName", "notification-integration"); builder.UseSetting("RabbitMQ:Password", "integration-only");
        builder.UseSetting("RabbitMQ:VirtualHost", "/"); builder.UseSetting("RabbitMQ:TlsEnabled", "false");
        builder.UseSetting("NotificationBroker:Publishers:company-membership-service", "company-integration");
        builder.UseSetting("NotificationBroker:Publishers:community-event-service", "community-integration");
        builder.UseSetting("Push:Fcm:Enabled", "true"); builder.UseSetting("Push:Fcm:ProjectId", "integration-project");
        builder.ConfigureTestServices(services =>
        {
            foreach (var d in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType != typeof(OwnedDatabaseStartup<NotificationDbContext>)
                && x.ImplementationType != typeof(NotificationBrokerWorker)).ToArray()) services.Remove(d);
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.RemoveAll<ITrustedNotificationIdentity>(); services.AddSingleton<ITrustedNotificationIdentity>(External);
            services.RemoveAll<IEmailTransport>(); services.AddSingleton<IEmailTransport>(External);
            services.RemoveAll<IMobilePushTransport>(); services.AddSingleton<IMobilePushTransport>(External);
            services.RemoveAll<IFcmRuntimeConfigurationSource>(); services.AddSingleton<IFcmRuntimeConfigurationSource>(External);
            services.RemoveAll<IInAppNotificationPublisher>(); services.AddSingleton<IInAppNotificationPublisher>(External);
        });
    }
}
