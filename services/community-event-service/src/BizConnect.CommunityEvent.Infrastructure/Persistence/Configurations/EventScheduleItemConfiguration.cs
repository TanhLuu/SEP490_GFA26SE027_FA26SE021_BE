using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class EventScheduleItemConfiguration : IEntityTypeConfiguration<EventScheduleItem>
{
    public void Configure(EntityTypeBuilder<EventScheduleItem> b)
    {
        EventColumns.Map(b, "event_schedule_items", nameof(EventScheduleItem.ScheduleItemId));
        b.ToTable("event_schedule_items", t =>
        {
            t.HasCheckConstraint("ck_event_schedule_description_length", "description IS NULL OR length(description) <= 2000");
            t.HasCheckConstraint("ck_event_schedule_order", "sort_order >= 0");
        });
        b.Property(i => i.Title).HasMaxLength(250).IsRequired();
        b.Property(i => i.Description).HasColumnType("text");
        b.ToTable("event_schedule_items", t => t.HasCheckConstraint("ck_event_schedule_time", "starts_at < ends_at"));
    }
}
