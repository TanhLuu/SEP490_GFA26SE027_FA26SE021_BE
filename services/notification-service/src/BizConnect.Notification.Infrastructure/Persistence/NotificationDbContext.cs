using BizConnect.Notification.Domain;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence;

public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    public DbSet<NotificationTopic> NotificationTopics => Set<NotificationTopic>();
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<NotificationTemplateVersion> NotificationTemplateVersions => Set<NotificationTemplateVersion>();
    public DbSet<NotificationRecord> Notifications => Set<NotificationRecord>();
    public DbSet<NotificationRecipient> NotificationRecipients => Set<NotificationRecipient>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();
    public DbSet<NotificationProvider> NotificationProviders => Set<NotificationProvider>();
    public DbSet<EmailConfiguration> EmailConfigurations => Set<EmailConfiguration>();
    public DbSet<DeliveryAttempt> DeliveryAttempts => Set<DeliveryAttempt>();
    public DbSet<NotificationSchedule> NotificationSchedules => Set<NotificationSchedule>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        NotificationModel.Configure(modelBuilder);
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(NotificationModel.Snake(property.Name));
                if ((Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(DateTimeOffset))
                    property.SetColumnType("timestamp with time zone");
            }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    { ValidateChanges(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    { ValidateChanges(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }
    private void ValidateChanges()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
        {
            if (entry is { Entity: NotificationTemplateVersion, State: EntityState.Modified } &&
                entry.OriginalValues[nameof(NotificationTemplateVersion.ActivatedAt)] is not null &&
                new[] { nameof(NotificationTemplateVersion.BodyTemplate), nameof(NotificationTemplateVersion.SubjectTemplate),
                    nameof(NotificationTemplateVersion.Locale), nameof(NotificationTemplateVersion.Channel), nameof(NotificationTemplateVersion.VersionNo),
                    nameof(NotificationTemplateVersion.NotificationTemplateId), nameof(NotificationTemplateVersion.CreatedAt), nameof(NotificationTemplateVersion.ActivatedAt) }
                .Any(name => entry.Property(name).IsModified))
                throw new ArgumentException("Activated template version content is immutable; create a new version.");
            if (entry is { Entity: EmailConfiguration email, State: EntityState.Modified })
                email.Version = checked((long)entry.OriginalValues[nameof(EmailConfiguration.Version)]! + 1);
            NotificationRules.Validate(entry.Entity);
            if (entry.Entity is EmailConfiguration config)
            {
                var provider = NotificationProviders.Local.FirstOrDefault(p => p.NotificationProviderId == config.NotificationProviderId)
                    ?? NotificationProviders.AsNoTracking().SingleOrDefault(p => p.NotificationProviderId == config.NotificationProviderId);
                if (provider is not null && provider.Channel != NotificationChannel.EMAIL)
                    throw new ArgumentException("Email configuration requires EMAIL provider metadata.");
            }
        }
    }
}

