using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> b)
    {
        EventColumns.Map(b, "events", nameof(Event.EventId));
        b.ToTable("events", t =>
        {
            t.HasCheckConstraint("ck_event_description_length", "description IS NULL OR length(description) <= 10000");
            t.HasCheckConstraint("ck_event_address_length", "address_text IS NULL OR length(address_text) <= 500");
        });
        b.Property(e => e.FeeAmount).HasPrecision(18, 2);
        b.Property(e => e.Title).HasMaxLength(250).IsRequired();
        b.Property(e => e.Description).HasColumnType("text");
        b.Property(e => e.EventFormat).HasConversion<string>().HasMaxLength(10).IsRequired();
        b.Property(e => e.Visibility).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.VenueName).HasMaxLength(200);
        b.Property(e => e.AddressText).HasColumnType("text");
        b.Property(e => e.OnlineUrl).HasMaxLength(1000);
        b.Property(e => e.CancellationReason).HasMaxLength(500);
        b.Property(e => e.Version).IsConcurrencyToken();
        b.HasMany(e => e.Schedule).WithOne().HasForeignKey(i => i.EventId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(e => e.Schedule).HasField("_schedule").UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(e => new { e.TenantId, e.Status, e.StartsAt }).HasDatabaseName("ix_events_tenant_status_starts_at");
        b.ToTable("events", t =>
        {
            t.HasCheckConstraint("ck_events_format", "(event_format = 'OFFLINE' AND online_url IS NULL AND (status IN ('DRAFT','CANCELLED') OR (length(trim(coalesce(venue_name,''))) > 0 AND length(trim(coalesce(address_text,''))) > 0))) OR (event_format = 'ONLINE' AND venue_name IS NULL AND address_text IS NULL AND (online_url IS NOT NULL OR status IN ('DRAFT','CANCELLED')))");
            t.HasCheckConstraint("ck_events_status", "status IN ('DRAFT','PUBLISHED','OPEN','CLOSED','CANCELLED','COMPLETED','CANCELLING')");
            t.HasCheckConstraint("ck_events_visibility", "visibility IN ('MEMBERS_ONLY','PUBLIC')");
            t.HasCheckConstraint("ck_events_capacity", "capacity IS NULL OR capacity > 0");
            t.HasCheckConstraint("ck_events_time", "starts_at < ends_at AND (registration_opens_at IS NULL OR registration_opens_at < starts_at) AND (registration_closes_at IS NULL OR registration_closes_at <= starts_at) AND (registration_opens_at IS NULL OR registration_closes_at IS NULL OR registration_opens_at < registration_closes_at)");
        });
    }
}
