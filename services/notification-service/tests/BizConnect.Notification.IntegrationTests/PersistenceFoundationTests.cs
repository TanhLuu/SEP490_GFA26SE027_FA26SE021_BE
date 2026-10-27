using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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
        Assert.Equal(db.Database.GetMigrations().Count(), (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Equal(0L, await fixture.SqlAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema=current_schema() AND table_name='notification_template_version' AND column_name='locale'"));
        var expected = new[] { "delivery_attempt", "device_token", "email_configuration", "fcm_configuration", "notification",
            "notification_preference", "notification_recipient", "notification_template",
            "notification_template_version", "notification_tenant_schemas", "outbox_message" };
        var actual = await db.Database.SqlQueryRaw<string>("SELECT tablename AS \"Value\" FROM pg_tables WHERE schemaname=current_schema() AND tablename <> '__EFMigrationsHistory'").ToListAsync();
        Assert.Equal(expected, actual.Order().ToArray());
        Assert.Equal(11L, await fixture.SqlAsync("SELECT count(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid=c.connamespace JOIN pg_class r ON r.oid=c.conrelid WHERE n.nspname=current_schema() AND contype='p' AND r.relname <> '__EFMigrationsHistory'"));
        Assert.Equal(3L, await fixture.SqlAsync("SELECT count(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid=c.connamespace WHERE n.nspname=current_schema() AND contype='f'"));
        Assert.Equal(0L, await fixture.SqlAsync("SELECT count(*) FROM pg_constraint c JOIN pg_class r ON r.oid=c.confrelid JOIN pg_namespace n ON n.oid=c.connamespace WHERE n.nspname=current_schema() AND contype='f' AND r.relnamespace <> c.connamespace"));
        Assert.Equal(1L, await fixture.SqlAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema=current_schema() AND data_type='jsonb'"));
        Assert.All(db.Model.GetEntityTypes().SelectMany(t => t.GetProperties()).Where(p => (Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType) == typeof(DateTimeOffset)), p => Assert.Equal("timestamp with time zone", p.GetColumnType()));
        Assert.Equal(1L, await fixture.SqlAsync("SELECT count(*) FROM pg_trigger t JOIN pg_class r ON r.oid=t.tgrelid JOIN pg_namespace n ON n.oid=r.relnamespace WHERE n.nspname=current_schema() AND NOT t.tgisinternal"));
        var index = (string)(await fixture.SqlAsync("SELECT indexdef FROM pg_indexes WHERE schemaname=current_schema() AND indexname='ux_email_configuration_one_active'"))!;
        Assert.Contains("UNIQUE", index); Assert.Contains("WHERE", index); Assert.Contains("ACTIVE", index);
        // Topics are code-catalog values stored on the rows; a blank code is refused by the database.
        await ExpectSql("23514", "INSERT INTO notification (notification_id,topic_code,source_service,created_at) VALUES ($1,' ','ExternalTest',now())", Guid.NewGuid());
        await Seed(db, true).SeedReferenceAsync();
        var notification = new NotificationRecord { NotificationId = Guid.NewGuid(), TopicCode = "EVENT_PUBLISHED",
            TenantId = Guid.NewGuid(), SourceService = "ExternalTest", SourceObjectId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow };
        var recipient = new NotificationRecipient { NotificationRecipientId = Guid.NewGuid(), NotificationId = notification.NotificationId,
            AccountId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow };
        db.Notifications.Add(notification); db.NotificationRecipients.Add(recipient); await db.SaveChangesAsync();
        // Random external Account/Tenant/source IDs require no IAM or business-service database access.
        Assert.Equal(recipient.AccountId, (await db.NotificationRecipients.SingleAsync()).AccountId);
        await ExpectSql("23503", "INSERT INTO notification_recipient (notification_recipient_id,notification_id,account_id,in_app_status,read_at,created_at) VALUES ($1,$2,$3,'UNREAD',NULL,now())", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExpectSql("23505", "INSERT INTO notification_recipient (notification_recipient_id,notification_id,account_id,in_app_status,read_at,created_at) VALUES ($1,$2,$3,'UNREAD',NULL,now())", Guid.NewGuid(), notification.NotificationId, recipient.AccountId);
        var email = Email();
        db.EmailConfigurations.Add(email); await db.SaveChangesAsync();
        Assert.Equal(0, email.Version);
        await using (var other = fixture.Context())
        {
            other.EmailConfigurations.Add(Email());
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
    }

    [Fact, Trait("Suite", "Infrastructure")]
    public async Task Seeds_are_guarded_atomic_concurrent_create_missing_only_and_preserve_admin_edits()
    {
        await using (var guarded = fixture.Context())
        {
            var seed = Seed(guarded, false);
            await seed.SeedReferenceAsync();
            // Only the migration-owned staff template (20261015020523_AddStaffWelcomeTemplate) exists; the guarded seed adds none.
            Assert.All(await guarded.NotificationTemplates.ToListAsync(), t => Assert.Equal(MigrationCatalog.Topic, t.TopicCode));
        }
        await using (var disabled = fixture.Context())
        { await Seed(disabled, false).SeedReferenceAsync(); Assert.All(await disabled.NotificationTemplates.ToListAsync(), t => Assert.Equal(MigrationCatalog.Topic, t.TopicCode)); }
        async Task RunReference()
        { await using var db = fixture.Context(); await Seed(db, true).SeedReferenceAsync(); }
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => RunReference()));
        await using (var reference = fixture.Context())
        {
            Assert.Equal(ReferenceCatalog.TemplateCount, await reference.NotificationTemplates.CountAsync());
            Assert.Equal(ReferenceCatalog.Versions, await reference.NotificationTemplateVersions.CountAsync());
            await Seed(reference, true).SeedReferenceAsync();
        }
        await using (var edited = fixture.Context())
        {
            var template = await edited.NotificationTemplates.SingleAsync(t => t.Code == "EMAIL_VERIFICATION_EMAIL"); template.Name = "Admin template"; template.Status = CatalogStatus.INACTIVE;
            var version = await edited.NotificationTemplateVersions.SingleAsync(v => v.NotificationTemplateId == template.NotificationTemplateId);
            version.SubjectTemplate = "Admin subject"; version.BodyTemplate = "Admin body";
            edited.NotificationTemplateVersions.Add(new() { TemplateVersionId = Guid.NewGuid(), NotificationTemplateId = template.NotificationTemplateId,
                VersionNo = 2, Channel = NotificationChannel.EMAIL, BodyTemplate = "Admin history", CreatedAt = DateTimeOffset.UtcNow });
            var config = Email(); config.Status = CatalogStatus.INACTIVE; config.IsDefault = false;
            config.FromDisplayName = "Administrator configuration"; edited.EmailConfigurations.Add(config);
            await edited.SaveChangesAsync();
        }
        async Task Restart()
        { await using var db = fixture.Context(); var seed = Seed(db, true); await seed.SeedReferenceAsync(); }
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Restart()));
        await using var after = fixture.Context();
        Assert.Equal(ReferenceCatalog.TemplateCount, await after.NotificationTemplates.CountAsync());
        Assert.Equal(ReferenceCatalog.Versions + 1, await after.NotificationTemplateVersions.CountAsync());
        Assert.Equal("Admin body", (await after.NotificationTemplateVersions.SingleAsync(v => v.VersionNo == 1 && v.TemplateVersionId == Guid.Parse("64000000-0000-4000-8000-000000000001"))).BodyTemplate);
        Assert.Equal("Admin template", (await after.NotificationTemplates.SingleAsync(t => t.Code == "EMAIL_VERIFICATION_EMAIL")).Name);
        Assert.Equal(CatalogStatus.INACTIVE, (await after.NotificationTemplates.SingleAsync(t => t.Code == "EMAIL_VERIFICATION_EMAIL")).Status);
        var persisted = await after.EmailConfigurations.SingleAsync(); Assert.Equal("Administrator configuration", persisted.FromDisplayName);
        Assert.Null(persisted.CredentialCiphertext); Assert.Null(persisted.CredentialKeyVersion); Assert.Equal(0, persisted.Version);
        Assert.Empty(await after.EmailConfigurations.Where(e => e.Status == CatalogStatus.ACTIVE).ToListAsync());
        Assert.Empty(await after.Notifications.ToListAsync()); Assert.Empty(await after.DeviceTokens.ToListAsync());
        Assert.Empty(await after.DeliveryAttempts.ToListAsync()); Assert.Empty(await after.OutboxMessages.ToListAsync());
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
            // An operator row already holds the id of a seeded template under another code.
            collision.NotificationTemplates.Add(new() { NotificationTemplateId = ReferenceCatalog.FirstTemplateId, Code = "OPERATOR_TEMPLATE",
                TopicCode = "EMAIL_VERIFICATION", Name = "Existing operator row" }); await collision.SaveChangesAsync(); collision.ChangeTracker.Clear();
            await Assert.ThrowsAsync<DbUpdateException>(() => Seed(collision, true).SeedReferenceAsync());
            // The failed seed rolled back; only the migration-owned staff template and the operator row remain, without new versions.
            Assert.Equal(new[] { MigrationCatalog.Topic + "_EMAIL", "OPERATOR_TEMPLATE" },
                (await collision.NotificationTemplates.Select(t => t.Code).ToListAsync()).Order().ToArray());
            Assert.All(await collision.NotificationTemplateVersions.ToListAsync(), v => Assert.NotEqual(ReferenceCatalog.FirstTemplateId, v.NotificationTemplateId));
        }
    }

    private async Task ExpectSql(string state, string sql, params object[] parameters)
    { var error = await Assert.ThrowsAsync<PostgresException>(() => fixture.SqlAsync(sql, parameters)); Assert.Equal(state, error.SqlState); }
    internal static NotificationSeedService Seed(NotificationDbContext db, bool reference) => new(db,
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["ReferenceSeed:Enabled"] = reference.ToString() }).Build(), TimeProvider.System);
    private static EmailConfiguration Email() => new()
    {
        EmailConfigurationId = Guid.NewGuid(), SmtpHost = "mail.example.invalid", SmtpPort = 2526,
        FromEmail = "sender@example.invalid", FromDisplayName = "Fixture only", IsDefault = true, Status = CatalogStatus.ACTIVE,
        CreatedByAccountId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-1), UpdatedAt = DateTimeOffset.UtcNow
    };
}
