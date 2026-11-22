using static BizConnect.Notification.Infrastructure.Persistence.Configurations.NotificationConfigurationSupport;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

public sealed class NotificationTemplateVersionConfiguration : IEntityTypeConfiguration<NotificationTemplateVersion>
{
    public void Configure(EntityTypeBuilder<NotificationTemplateVersion> builder)
    {
        builder.ToTable("notification_template_version");
        builder.HasKey(nameof(NotificationTemplateVersion.TemplateVersionId));
        builder.Property<Guid>(nameof(NotificationTemplateVersion.TemplateVersionId)).ValueGeneratedNever();
        builder.Property(e => e.SubjectTemplate).HasColumnType("text");
        builder.Property(e => e.BodyTemplate).HasColumnType("text").IsRequired();
        Check(builder, "body", "length(btrim(body_template)) > 0");
        Enum<NotificationTemplateVersion, NotificationChannel>(builder, "Channel", "channel");
        Check(builder, "version", "version_no > 0");
        builder.HasIndex(e => new { e.NotificationTemplateId, e.VersionNo, e.Channel }).IsUnique();
        builder.HasIndex(e => new { e.NotificationTemplateId, e.Channel }).IsUnique()
            .HasFilter("is_active = TRUE").HasDatabaseName("ux_template_version_active");
        Check(builder, "activation", "(NOT is_active OR activated_at IS NOT NULL) AND (activated_at IS NULL OR activated_at >= created_at)");
        builder.ToTable(t => t.HasTrigger("tr_template_version_history"));
        builder.HasOne<NotificationTemplate>().WithMany().HasForeignKey(e => e.NotificationTemplateId).OnDelete(DeleteBehavior.Restrict);
    }
}
