using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Infrastructure.Persistence;
using BizConnect.Notification.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

public sealed class TemplateLocaleMigrationTests
{
    [Fact]
    public void Locale_removal_generates_consistent_model_indexes_history_trigger_and_valid_rollback_without_database_access()
    {
        using var db = new NotificationDbContext(new DbContextOptionsBuilder<NotificationDbContext>()
            .UseNpgsql("Host=localhost;Database=notification_db;Username=notification_user;Password=not-used").Options);
        Assert.Null(db.Model.FindEntityType(typeof(NotificationTemplateVersion))!.FindProperty("Locale"));
        var indexes = db.Model.FindEntityType(typeof(NotificationTemplateVersion))!.GetIndexes().Where(i => i.IsUnique).ToArray();
        Assert.Contains(indexes, i => i.Properties.Select(p => p.Name).SequenceEqual(["NotificationTemplateId", "VersionNo", "Channel"]));
        Assert.Contains(indexes, i => i.Properties.Select(p => p.Name).SequenceEqual(["NotificationTemplateId", "Channel"]) && i.GetFilter() == "is_active = TRUE");
        var migration = new RemoveTemplateLocale();
        Assert.Equal("locale", Assert.Single(migration.UpOperations.OfType<DropColumnOperation>()).Name);
        Assert.Empty(migration.UpOperations.OfType<DropTableOperation>());
        Assert.Equal("vi-VN", Assert.Single(migration.DownOperations.OfType<AddColumnOperation>()).DefaultValue);
        var sql = db.GetService<IMigrator>().GenerateScript("20261002191226_InvitationRecipientWithoutAccount", "20261010070745_RemoveTemplateLocale");
        Assert.Contains("LOCK TABLE notification_template_version", sql);
        Assert.Contains("multiple active", sql);
        Assert.Contains("duplicate template", sql);
        Assert.Contains("CREATE OR REPLACE FUNCTION protect_template_version_history", sql);
        Assert.DoesNotContain("NEW.locale", sql);
        Assert.DoesNotContain("OLD.locale", sql);
        Assert.Contains("DROP COLUMN locale", sql);
        Assert.Contains("Activated template history is immutable", sql);
    }
}
