using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.IntegrationTests;

public sealed class DemoTopicCleanupTests : IAsyncLifetime
{
    private readonly PostgresFixture fixture = new();
    public Task InitializeAsync() => fixture.InitializeAsync();
    public Task DisposeAsync() => fixture.DisposeAsync();

    [Fact]
    public async Task Public_cleanup_removes_only_demo_dependencies_and_restores_template_history_protection()
    {
        await using var db = fixture.Context();
        await db.GetService<IMigrator>().MigrateAsync("20261027014248_DropTopicAndProviderTables");
        var templatesBefore = await db.Set<NotificationTemplate>().CountAsync();
        var versionsBefore = await db.Set<NotificationTemplateVersion>().CountAsync();
        var kept = Seed(db, "EVENT_PUBLISHED", includeTemplate: true);
        Seed(db, "DEMO_COMMUNITY_ACTIVITY", includeTemplate: true);
        await db.SaveChangesAsync();
        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(kept, (await db.Set<NotificationRecord>().SingleAsync()).NotificationId);
        Assert.Single(await db.Set<NotificationRecipient>().ToListAsync());
        Assert.Single(await db.Set<DeliveryAttempt>().ToListAsync());
        Assert.Equal("EVENT_PUBLISHED", (await db.Set<NotificationPreference>().SingleAsync()).TopicCode);
        Assert.Equal(templatesBefore + 1, await db.Set<NotificationTemplate>().CountAsync());
        Assert.False(await db.Set<NotificationTemplate>().AnyAsync(t => t.TopicCode == "DEMO_COMMUNITY_ACTIVITY"));
        Assert.Equal(versionsBefore + 1, await db.Set<NotificationTemplateVersion>().CountAsync());
        var protectedHistory = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM public.notification_template_version"));
        Assert.Contains("immutable", protectedHistory.MessageText);
        var rejected = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("UPDATE public.notification SET topic_code='UNKNOWN_TOPIC'"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, rejected.SqlState);
    }

    [Fact]
    public async Task Association_cleanup_leaves_public_and_other_associations_untouched()
    {
        var schema = "t_" + Guid.NewGuid().ToString("N");
        await fixture.SqlAsync($"CREATE SCHEMA \"{schema}\"");
        try
        {
            var connection = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { SearchPath = schema }.ConnectionString;
            await using var migrationDb = new NotificationAssociationDbContext(
                TenantSchemaProvisioner.Options<NotificationAssociationDbContext>(connection, schema));
            await migrationDb.GetService<IMigrator>().MigrateAsync("20261027014251_DropTopicAndProviderTables");
            await using var db = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(connection).Options);
            var kept = Seed(db, "EVENT_PUBLISHED", includeTemplate: false);
            Seed(db, "DEMO_COMMUNITY_ACTIVITY", includeTemplate: false);
            await db.SaveChangesAsync();
            await using (var publicDb = fixture.Context())
            {
                Seed(publicDb, "EVENT_PUBLISHED", includeTemplate: false);
                await publicDb.SaveChangesAsync();
            }
            await migrationDb.Database.MigrateAsync();
            db.ChangeTracker.Clear();
            Assert.Equal(kept, (await db.Set<NotificationRecord>().SingleAsync()).NotificationId);
            Assert.Single(await db.Set<NotificationRecipient>().ToListAsync());
            Assert.Single(await db.Set<DeliveryAttempt>().ToListAsync());
            Assert.Equal(1L, await fixture.SqlAsync("SELECT count(*) FROM public.notification"));
        }
        finally { await fixture.SqlAsync($"DROP SCHEMA \"{schema}\" CASCADE"); }
    }

    private static Guid Seed(NotificationDbContext db, string topic, bool includeTemplate)
    {
        var now = DateTimeOffset.UtcNow;
        var id = Guid.NewGuid(); var recipient = Guid.NewGuid();
        db.Add(new NotificationRecord { NotificationId = id, TopicCode = topic, SourceService = "cleanup-test", CreatedAt = now });
        db.Add(new NotificationRecipient { NotificationRecipientId = recipient, NotificationId = id, AccountId = Guid.NewGuid(), CreatedAt = now });
        db.Add(new DeliveryAttempt { DeliveryAttemptId = Guid.NewGuid(), NotificationRecipientId = recipient, Channel = NotificationChannel.IN_APP, AttemptNo = 1, Status = DeliveryStatus.SENT, AttemptedAt = now });
        if (includeTemplate)
        {
            var template = Guid.NewGuid();
            db.Add(new NotificationPreference { NotificationPreferenceId = Guid.NewGuid(), AccountId = Guid.NewGuid(), TopicCode = topic, Channel = NotificationChannel.IN_APP });
            db.Add(new NotificationTemplate { NotificationTemplateId = template, TopicCode = topic, Code = "TEST_" + template.ToString("N").ToUpperInvariant(), Name = topic });
            db.Add(new NotificationTemplateVersion { TemplateVersionId = Guid.NewGuid(), NotificationTemplateId = template, VersionNo = 1, Channel = NotificationChannel.IN_APP, BodyTemplate = "Test", CreatedAt = now, ActivatedAt = now, IsActive = true });
        }
        return id;
    }
}
