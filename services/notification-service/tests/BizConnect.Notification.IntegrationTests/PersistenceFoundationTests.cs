using System.Text.Json;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Xunit;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.IntegrationTests;

public sealed class PersistenceFoundationTests : IAsyncLifetime
{
    private readonly PostgresFixture fixture = new();
    public Task InitializeAsync() => fixture.InitializeAsync();
    public Task DisposeAsync() => fixture.DisposeAsync();

    [Fact, Trait("Suite", "Infrastructure")]
    public async Task Baseline_schema_constraints_external_ids_and_config_concurrency_are_enforced()
    {
        await using var db = fixture.Context();
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(4, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Equal(0L, await fixture.SqlAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema=current_schema() AND table_name='notification_template_version' AND column_name='locale'"));
        var expected = new[] { "delivery_attempt", "device_token", "email_configuration", "inbox_message", "notification",
            "notification_preference", "notification_provider", "notification_recipient", "notification_schedule", "notification_template",
            "notification_template_version", "notification_topic", "outbox_message" };
        var actual = await db.Database.SqlQueryRaw<string>("SELECT tablename AS \"Value\" FROM pg_tables WHERE schemaname=current_schema() AND tablename <> '__EFMigrationsHistory'").ToListAsync();
        Assert.Equal(expected, actual.Order().ToArray());
        Assert.Equal(13L, await fixture.SqlAsync("SELECT count(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid=c.connamespace JOIN pg_class r ON r.oid=c.conrelid WHERE n.nspname=current_schema() AND contype='p' AND r.relname <> '__EFMigrationsHistory'"));
        Assert.Equal(8L, await fixture.SqlAsync("SELECT count(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid=c.connamespace WHERE n.nspname=current_schema() AND contype='f'"));
        Assert.Equal(0L, await fixture.SqlAsync("SELECT count(*) FROM pg_constraint c JOIN pg_class r ON r.oid=c.confrelid JOIN pg_namespace n ON n.oid=c.connamespace WHERE n.nspname=current_schema() AND contype='f' AND r.relnamespace <> c.connamespace"));
        Assert.Equal(2L, await fixture.SqlAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema=current_schema() AND data_type='jsonb'"));
        Assert.All(db.Model.GetEntityTypes().SelectMany(t => t.GetProperties()).Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) == typeof(DateTimeOffset)), p => Assert.Equal("timestamp with time zone", p.GetColumnType()));
        Assert.Equal(3L, await fixture.SqlAsync("SELECT count(*) FROM pg_trigger t JOIN pg_class r ON r.oid=t.tgrelid JOIN pg_namespace n ON n.oid=r.relnamespace WHERE n.nspname=current_schema() AND NOT t.tgisinternal"));
        var index = (string)(await fixture.SqlAsync("SELECT indexdef FROM pg_indexes WHERE schemaname=current_schema() AND indexname='ux_email_configuration_one_active'"))!;
        Assert.Contains("UNIQUE", index); Assert.Contains("WHERE", index); Assert.Contains("ACTIVE", index);
        await ExpectSql("23514", "INSERT INTO notification_topic (notification_topic_id,code,name,is_mandatory,status) VALUES ($1,'BAD','Valid',false,'INVALID')", Guid.NewGuid());
        await ExpectSql("23514", "INSERT INTO notification_topic (notification_topic_id,code,name,is_mandatory,status) VALUES ($1,'BAD',' ',false,'ACTIVE')", Guid.NewGuid());
        await Seed(db, "Testing", true, false).SeedReferenceAsync();
        await ExpectSql("23505", "INSERT INTO notification_topic (notification_topic_id,code,name,is_mandatory,status) VALUES ($1,'EMAIL_VERIFICATION','Duplicate',true,'ACTIVE')", Guid.NewGuid());
        var topic = await db.NotificationTopics.FirstAsync();
        var notification = new NotificationRecord { NotificationId = Guid.NewGuid(), NotificationTopicId = topic.NotificationTopicId,
            TenantId = Guid.NewGuid(), SourceService = "ExternalTest", SourceObjectId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow };
        var recipient = new NotificationRecipient { NotificationRecipientId = Guid.NewGuid(), NotificationId = notification.NotificationId,
            AccountId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow };
        db.Notifications.Add(notification); db.NotificationRecipients.Add(recipient); await db.SaveChangesAsync();
        // Random external Account/Tenant/source IDs require no IAM or business-service database access.
        Assert.Equal(recipient.AccountId, (await db.NotificationRecipients.SingleAsync()).AccountId);
        await ExpectSql("23503", "INSERT INTO notification_recipient (notification_recipient_id,notification_id,account_id,in_app_status,read_at,created_at) VALUES ($1,$2,$3,'UNREAD',NULL,now())", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExpectSql("23505", "INSERT INTO notification_recipient (notification_recipient_id,notification_id,account_id,in_app_status,read_at,created_at) VALUES ($1,$2,$3,'UNREAD',NULL,now())", Guid.NewGuid(), notification.NotificationId, recipient.AccountId);
        await ExpectSql("23001", "DELETE FROM notification_topic WHERE notification_topic_id=$1", topic.NotificationTopicId);
        var provider = await db.NotificationProviders.SingleAsync();
        var email = Email(provider.NotificationProviderId);
        db.EmailConfigurations.Add(email); await db.SaveChangesAsync();
        Assert.Equal(0, email.Version);
        await using (var other = fixture.Context())
        {
            other.EmailConfigurations.Add(Email(provider.NotificationProviderId));
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync());
            Assert.Equal("23505", Assert.IsType<PostgresException>(error.InnerException).SqlState);
        }
        await using (var first = fixture.Context())
        await using (var second = fixture.Context())
        {
            var a = await first.EmailConfigurations.SingleAsync(); var b = await second.EmailConfigurations.SingleAsync();
            a.FromDisplayName = "Admin edit"; b.FromDisplayName = "Stale edit";
            await first.SaveChangesAsync(); Assert.Equal(1, a.Version);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        }
        await ExpectSql("23514", "UPDATE email_configuration SET credential_key_version='external-v1' WHERE email_configuration_id=$1", email.EmailConfigurationId);
        await ExpectSql("23514", "UPDATE email_configuration SET smtp_port=0 WHERE email_configuration_id=$1", email.EmailConfigurationId);
        await ExpectSql("23514", "UPDATE notification_provider SET channel='PUSH' WHERE notification_provider_id=$1", provider.NotificationProviderId);
        var push = new NotificationProvider { NotificationProviderId = Guid.NewGuid(), ProviderCode = "TEST_PUSH", Name = "Test", Channel = NotificationChannel.PUSH };
        db.NotificationProviders.Add(push); await db.SaveChangesAsync();
        await ExpectSql("23514", "UPDATE email_configuration SET notification_provider_id=$1 WHERE email_configuration_id=$2", push.NotificationProviderId, email.EmailConfigurationId);
        await ExpectSql("23514", "INSERT INTO inbox_message (event_id,event_type,producer_service,aggregate_type,aggregate_id,payload_version,payload,occurred_at,received_at,processed_at,status,retry_count,last_error) VALUES ($1,'Notice','External',NULL,NULL,1,'[]',now(),now(),NULL,'PENDING',0,NULL)", Guid.NewGuid());
        await ExpectSql("23514", "INSERT INTO notification_schedule (notification_schedule_id,tenant_id,topic_code,source_object_type,source_object_id,scheduled_at,status,created_at) VALUES ($1,NULL,'NOTICE','External',$2,now()-interval '1 hour','SCHEDULED',now())", Guid.NewGuid(), Guid.NewGuid());
    }

    [Fact, Trait("Suite", "Infrastructure")]
    public async Task Seeds_are_guarded_atomic_concurrent_create_missing_only_and_preserve_admin_edits()
    {
        foreach (var environment in new[] { "Production", "Staging", "Testing" })
        {
            await using var guarded = fixture.Context();
            var seed = Seed(guarded, environment, false, true);
            await seed.SeedReferenceAsync(); await seed.SeedDevelopmentAsync();
            Assert.Empty(await guarded.NotificationTopics.ToListAsync());
        }
        await using (var disabled = fixture.Context())
        { await Seed(disabled, "Development", false, false).SeedDevelopmentAsync(); Assert.Empty(await disabled.NotificationTopics.ToListAsync()); }
        async Task RunReference()
        { await using var db = fixture.Context(); await Seed(db, "Production", true, false).SeedReferenceAsync(); }
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => RunReference()));
        await using (var reference = fixture.Context())
        {
            Assert.Equal(5, await reference.NotificationTopics.CountAsync()); Assert.Equal(5, await reference.NotificationTemplates.CountAsync());
            Assert.Equal(6, await reference.NotificationTemplateVersions.CountAsync()); Assert.Single(await reference.NotificationProviders.ToListAsync());
            await Seed(reference, "Development", true, true).SeedDevelopmentAsync();
        }
        await using (var edited = fixture.Context())
        {
            var topic = await edited.NotificationTopics.SingleAsync(t => t.Code == "EMAIL_VERIFICATION"); topic.Name = "Admin topic"; topic.Status = CatalogStatus.INACTIVE;
            var template = await edited.NotificationTemplates.SingleAsync(t => t.Code == "EMAIL_VERIFICATION_EMAIL"); template.Name = "Admin template"; template.Status = CatalogStatus.INACTIVE;
            var version = await edited.NotificationTemplateVersions.SingleAsync(v => v.NotificationTemplateId == template.NotificationTemplateId);
            version.SubjectTemplate = "Admin subject"; version.BodyTemplate = "Admin body";
            edited.NotificationTemplateVersions.Add(new() { TemplateVersionId = Guid.NewGuid(), NotificationTemplateId = template.NotificationTemplateId,
                VersionNo = 2, Channel = NotificationChannel.EMAIL, BodyTemplate = "Admin history", CreatedAt = DateTimeOffset.UtcNow });
            var provider = await edited.NotificationProviders.SingleAsync(p => p.ProviderCode == "SMTP"); provider.Name = "Admin provider";
            var config = Email(provider.NotificationProviderId); config.Status = CatalogStatus.INACTIVE; config.IsDefault = false;
            config.FromDisplayName = "Administrator configuration"; edited.EmailConfigurations.Add(config);
            await edited.SaveChangesAsync();
        }
        async Task Restart()
        { await using var db = fixture.Context(); var seed = Seed(db, "Development", true, true); await seed.SeedReferenceAsync(); await seed.SeedDevelopmentAsync(); }
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Restart()));
        await using var after = fixture.Context();
        Assert.Equal(6, await after.NotificationTopics.CountAsync()); Assert.Equal(6, await after.NotificationTemplates.CountAsync());
        Assert.Equal(9, await after.NotificationTemplateVersions.CountAsync()); Assert.Single(await after.NotificationProviders.ToListAsync());
        Assert.Equal("Admin body", (await after.NotificationTemplateVersions.SingleAsync(v => v.VersionNo == 1 && v.TemplateVersionId == Guid.Parse("64000000-0000-4000-8000-000000000001"))).BodyTemplate);
        Assert.Equal("Admin template", (await after.NotificationTemplates.SingleAsync(t => t.Code == "EMAIL_VERIFICATION_EMAIL")).Name);
        Assert.Equal(CatalogStatus.INACTIVE, (await after.NotificationTopics.SingleAsync(t => t.Code == "EMAIL_VERIFICATION")).Status);
        var persisted = await after.EmailConfigurations.SingleAsync(); Assert.Equal("Administrator configuration", persisted.FromDisplayName);
        Assert.Null(persisted.CredentialCiphertext); Assert.Null(persisted.CredentialKeyVersion); Assert.Equal(0, persisted.Version);
        Assert.Empty(await after.EmailConfigurations.Where(e => e.Status == CatalogStatus.ACTIVE).ToListAsync());
        Assert.Empty(await after.Notifications.ToListAsync()); Assert.Empty(await after.DeviceTokens.ToListAsync());
        Assert.Empty(await after.DeliveryAttempts.ToListAsync()); Assert.Empty(await after.InboxMessages.ToListAsync()); Assert.Empty(await after.OutboxMessages.ToListAsync());
        foreach (var resource in typeof(NotificationSeedService).Assembly.GetManifestResourceNames())
        {
            using var stream = typeof(NotificationSeedService).Assembly.GetManifestResourceStream(resource)!; using var reader = new StreamReader(stream);
            var data = await reader.ReadToEndAsync(); Assert.DoesNotContain("smtp.gmail.com", data); Assert.DoesNotContain("smtp.office365.com", data);
            Assert.DoesNotContain("credential", data, StringComparison.OrdinalIgnoreCase); Assert.DoesNotContain("smtpHost", data);
        }
        // A seed collision cannot leave half a new reference graph behind.
        await using var isolated = new PostgresFixture(); await isolated.InitializeAsync();
        await using (var collision = isolated.Context())
        {
            collision.NotificationProviders.Add(new() { NotificationProviderId = Guid.Parse("61000000-0000-4000-8000-000000000001"), ProviderCode = "OPERATOR_PROVIDER",
                Name = "Existing operator row", Channel = NotificationChannel.EMAIL }); await collision.SaveChangesAsync(); collision.ChangeTracker.Clear();
            await Assert.ThrowsAsync<DbUpdateException>(() => Seed(collision, "Development", true, true).SeedReferenceAsync());
            Assert.Empty(await collision.NotificationTopics.ToListAsync()); Assert.Empty(await collision.NotificationTemplates.ToListAsync());
            Assert.Single(await collision.NotificationProviders.ToListAsync());
        }
    }

    private async Task ExpectSql(string state, string sql, params object[] parameters)
    { var error = await Assert.ThrowsAsync<PostgresException>(() => fixture.SqlAsync(sql, parameters)); Assert.Equal(state, error.SqlState); }
    internal static NotificationSeedService Seed(NotificationDbContext db, string environment, bool reference, bool development) => new(db,
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["ReferenceSeed:Enabled"] = reference.ToString(), ["DevelopmentSeed:Enabled"] = development.ToString() }).Build(), new EnvironmentStub(environment), TimeProvider.System);
    private sealed class EnvironmentStub(string name) : IHostEnvironment
    { public string EnvironmentName { get; set; } = name; public string ApplicationName { get; set; } = "NotificationTests";
      public string ContentRootPath { get; set; } = ""; public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider(); }
    private static EmailConfiguration Email(Guid provider) => new()
    {
        EmailConfigurationId = Guid.NewGuid(), NotificationProviderId = provider, SmtpHost = "mail.example.invalid", SmtpPort = 2526,
        FromEmail = "sender@example.invalid", FromDisplayName = "Fixture only", IsDefault = true, Status = CatalogStatus.ACTIVE,
        CreatedByAccountId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-1), UpdatedAt = DateTimeOffset.UtcNow
    };
}
