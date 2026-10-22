using BizConnect.Notification.Infrastructure.EmailDelivery;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Application.InApp;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Infrastructure;
using BizConnect.Notification.Infrastructure.InApp;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

/// <summary>Per-association schemas for notification: an association's notifications live in t_&lt;tenant&gt;, those
/// without an association in public, and an account's inbox spans both.</summary>
public sealed class AssociationSchemaPostgresTests : IAsyncLifetime
{
    private readonly PostgresFixture fixture = new();
    public Task InitializeAsync() => fixture.InitializeAsync();
    public Task DisposeAsync() => fixture.DisposeAsync();

    private sealed class PushDisabled : IFcmRuntimeConfigurationSource
    {
        public Task<FcmConfigurationView> GetStateAsync(CancellationToken ct) => Task.FromResult(new FcmConfigurationView(false, false, "NONE", null, null, false, null, null));
        public Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct) => throw new NotSupportedException();
    }

    private TenantSchemaRegistry Registry() => new(NpgsqlDataSource.Create(fixture.ConnectionString), TimeProvider.System, "public.notification_tenant_schemas");

    private TenantSchemaProvisioner Provisioner(TenantSchemaRegistry registry) => new(fixture.ConnectionString, registry,
        (connection, schema) => new NotificationAssociationDbContext(TenantSchemaProvisioner.Options<NotificationAssociationDbContext>(connection, schema)),
        "notification-tenant-schema");

    private NotificationDbContext Db(TenantSchemaRegistry registry)
    {
        var session = new TenantSessionInterceptor(new SchemaTenantSearchPath(TenantStorageMode.Isolated, registry, "public"));
        return new(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(fixture.ConnectionString)
            .AddInterceptors(session, new TenantCommandGuard(session)).Options);
    }

    private static InAppNotificationRequest Request(Guid? tenant, Guid account, string title) =>
        new(Guid.NewGuid(), InAppTopics.EventPublished, tenant, title, "Nội dung", null, null, [account]);

    [Fact, Trait("Suite", "Infrastructure")]
    public async Task Association_notifications_live_in_their_schema_and_the_inbox_spans_public_and_schemas()
    {
        var registry = Registry();
        var provisioner = Provisioner(registry);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Assert.Equal("READY", (await provisioner.EnsureAsync(a, default)).Status);
        Assert.Equal("READY", (await provisioner.EnsureAsync(b, default)).Status);
        // Only the three association tables are in the schema; platform tables stay in public.
        Assert.Equal(3L, await fixture.SqlAsync($"SELECT count(*) FROM pg_tables WHERE schemaname = '{TenantSchemaNames.For(a)}' AND tablename <> '__EFMigrationsHistory'"));

        var fanOut = new TenantFanOut(new TenantSchemaSettings(TenantStorageMode.Isolated), registry);
        var account = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var db = Db(registry))
        {
            var store = new PostgresInAppNotificationStore(db, new PushDisabled(), fanOut);
            await store.CreateAsync("community-event-service", Request(a, account, "Sự kiện A"), now.AddMinutes(-2), default);
            await store.CreateAsync("community-event-service", Request(b, account, "Sự kiện B"), now.AddMinutes(-1), default);
            await store.CreateAsync("platform-tenant-service", Request(null, account, "Thông báo nền tảng"), now, default);
        }
        Assert.Equal(1L, await fixture.SqlAsync($"SELECT count(*) FROM \"{TenantSchemaNames.For(a)}\".notification"));
        Assert.Equal(1L, await fixture.SqlAsync($"SELECT count(*) FROM \"{TenantSchemaNames.For(b)}\".notification"));
        Assert.Equal(1L, await fixture.SqlAsync("SELECT count(*) FROM public.notification WHERE tenant_id IS NULL"));
        Assert.Equal(0L, await fixture.SqlAsync("SELECT count(*) FROM public.notification WHERE tenant_id IS NOT NULL"));

        await using (var db = Db(registry))
        {
            var store = new PostgresInAppNotificationStore(db, new PushDisabled(), fanOut);
            var page = await store.ListAsync(account, false, 1, 2, default);
            Assert.Equal(3, page.Total);
            Assert.Equal(3, page.UnreadCount);
            Assert.Equal(["Thông báo nền tảng", "Sự kiện B"], page.Items.Select(i => i.Title).ToArray());
            var second = await store.ListAsync(account, false, 2, 2, default);
            var last = Assert.Single(second.Items);
            Assert.Equal(("Sự kiện A", a), (last.Title, last.TenantId!.Value));

            Assert.True(await store.MarkReadAsync(account, last.NotificationId, now, default));
            Assert.False(await store.MarkReadAsync(Guid.NewGuid(), last.NotificationId, now, default));
            Assert.Equal(2, await store.UnreadCountAsync(account, default));
            Assert.NotNull((await store.GetAsync(account, last.NotificationId, default))!.ReadAt);
            Assert.Equal(2, await store.MarkAllReadAsync(account, now, default));
            Assert.Equal(0, await store.UnreadCountAsync(account, default));
        }

        // An association without a READY schema is unavailable rather than written to public.
        await using (var db = Db(registry))
        {
            var store = new PostgresInAppNotificationStore(db, new PushDisabled(), fanOut);
            var error = await Assert.ThrowsAnyAsync<Exception>(() => store.CreateAsync("community-event-service", Request(Guid.NewGuid(), account, "X"), now, default));
            Assert.True(TenantStorageUnavailableException.IsCause(error));
        }
    }

    [Fact, Trait("Suite", "Infrastructure")]
    public async Task Cutover_copies_association_notifications_and_keeps_platform_notifications_in_public()
    {
        var registry = Registry();
        var tenant = Guid.NewGuid();
        var account = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        // Written before tenancy: shared storage, everything in public.
        await using (var shared = fixture.Context())
        {
            var store = new PostgresInAppNotificationStore(shared, new PushDisabled());
            await store.CreateAsync("community-event-service", Request(tenant, account, "Sự kiện"), now.AddMinutes(-1), default);
            await store.CreateAsync("platform-tenant-service", Request(null, account, "Nền tảng"), now, default);
        }
        var cutover = new TenantSchemaCutover(registry, Provisioner(registry), NotificationTenantCutover.Model());
        var trial = await cutover.RunAsync(true, default);
        Assert.Null(await registry.FindAsync(tenant, default));
        var report = await cutover.RunAsync(false, default);
        var moved = Assert.Single(report.Tenants);
        Assert.Equal(tenant, moved.TenantId);
        Assert.Equal(Assert.Single(trial.Tenants).Tables.Sum(t => t.Rows), moved.Tables.Sum(t => t.Rows));
        Assert.Equal("READY", (await registry.FindAsync(tenant, default))!.Status);
        var schema = TenantSchemaNames.For(tenant);
        Assert.Equal(1L, await fixture.SqlAsync($"SELECT count(*) FROM \"{schema}\".notification"));
        Assert.Equal(1L, await fixture.SqlAsync($"SELECT count(*) FROM \"{schema}\".notification_recipient"));
        Assert.Equal(0L, await fixture.SqlAsync($"SELECT count(*) FROM \"{schema}\".notification WHERE tenant_id IS NULL"));

        // Isolated: the inbox shows each notification once (public's copy of the association's row is not shown).
        var fanOut = new TenantFanOut(new TenantSchemaSettings(TenantStorageMode.Isolated), registry);
        await using var db = Db(registry);
        var page = await new PostgresInAppNotificationStore(db, new PushDisabled(), fanOut).ListAsync(account, false, 1, 10, default);
        Assert.Equal(["Nền tảng", "Sự kiện"], page.Items.Select(i => i.Title).ToArray());
        Assert.Equal(2, page.Total);
    }

    [Fact, Trait("Suite", "Infrastructure")]
    public void Cutover_moves_only_notifications_their_recipients_and_attempts()
    {
        Assert.Equal(["delivery_attempt", "notification", "notification_recipient"], NotificationTenantCutover.Model().AssociationTables.Order().ToArray());
        Assert.Empty(NotificationTenantCutover.Model().MessageTables);
    }

    [Fact, Trait("Suite", "Infrastructure")]
    public async Task Email_deliveries_follow_the_ambient_scope_platform_in_public_and_association_in_its_schema()
    {
        var registry = Registry();
        var a = Guid.NewGuid();
        Assert.Equal("READY", (await Provisioner(registry).EnsureAsync(a, default)).Status);
        await using (var db = Db(registry))
        {
            db.NotificationProviders.Add(new() { NotificationProviderId = GlobalSmtp.ProviderId, ProviderCode = GlobalSmtp.ProviderCode,
                Name = "Platform SMTP", Channel = NotificationChannel.EMAIL });
            await db.SaveChangesAsync();
        }
        // Staff-welcome topic/version are created by migration 20261015020523 in every environment.
        var topic = Guid.Parse("62000000-0000-4000-8000-000000000011");
        var version = Guid.Parse("64000000-0000-4000-8000-000000000011");
        DeliveryClaim Claim() => new(Guid.NewGuid(), Guid.NewGuid(), "ASSOCIATION_STAFF_WELCOME_EMAIL", topic, version, GlobalSmtp.ProviderId);
        var platform = Claim();
        var association = Claim();
        DeliveryIdentity Identity(DeliveryClaim claim) => new(claim.RequestId, claim.RecipientAccountId, claim.TemplateCode);

        await using (var db = Db(registry))
            Assert.NotNull((await new PostgresEmailDeliveryStore(db, TimeProvider.System).ClaimAsync(platform, default)).ClaimedAttemptId);
        await using (var db = Db(registry))
        using (TenantData.ForTenant(a))
        {
            var store = new PostgresEmailDeliveryStore(db, TimeProvider.System);
            var (attempt, existing) = await store.ClaimAsync(association, default);
            Assert.Null(existing);
            await store.CompleteAsync(attempt!.Value, new EmailTransportResult(TransportCategory.Success), default);
            Assert.True((await store.FindAsync(Identity(association), default))!.Accepted);
            // A replay in the same association scope is answered from its record, never a second send.
            Assert.Equal(attempt, (await store.ClaimAsync(association, default)).Existing!.DeliveryAttemptId);
            Assert.Null(await store.FindAsync(Identity(platform), default));
        }
        var schema = TenantSchemaNames.For(a);
        Assert.Equal(1L, await fixture.SqlAsync("SELECT count(*) FROM public.notification WHERE source_service = 'Notification.EmailDelivery' AND tenant_id IS NULL"));
        Assert.Equal(0L, await fixture.SqlAsync("SELECT count(*) FROM public.notification WHERE source_service = 'Notification.EmailDelivery' AND tenant_id IS NOT NULL"));
        Assert.Equal(1L, await fixture.SqlAsync($"SELECT count(*) FROM \"{schema}\".notification WHERE source_service = 'Notification.EmailDelivery' AND tenant_id = '{a}'"));
        Assert.Equal(1L, await fixture.SqlAsync($"SELECT count(*) FROM \"{schema}\".delivery_attempt WHERE status = 'SENT'"));
    }
}
