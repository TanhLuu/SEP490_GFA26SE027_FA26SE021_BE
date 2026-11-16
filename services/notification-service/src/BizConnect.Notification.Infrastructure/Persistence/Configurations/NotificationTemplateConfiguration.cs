using static BizConnect.Notification.Infrastructure.Persistence.Configurations.NotificationConfigurationSupport;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

public sealed class NotificationTemplateConfiguration : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> builder)
    {
        builder.ToTable("notification_template");
        builder.HasKey(nameof(NotificationTemplate.NotificationTemplateId));
        builder.Property<Guid>(nameof(NotificationTemplate.NotificationTemplateId)).ValueGeneratedNever();
        Text(builder, "Code", 120);
        Text(builder, "Name", 150);
        Enum<NotificationTemplate, CatalogStatus>(builder, "Status", "status");
        builder.HasIndex(e => e.Code).IsUnique();
        // Topic codes come from the code catalog (InAppTopics and the e-mail templates); there is no topic table.
        Text(builder, "TopicCode", 120);
    }
}
