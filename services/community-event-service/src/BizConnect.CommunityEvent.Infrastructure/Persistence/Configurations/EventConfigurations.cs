using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;
internal static class EventColumns
{
    public static void Map<T>(EntityTypeBuilder<T> b, string table, string key)
        where T : class
    {
        b.ToTable(table);
        b.HasKey(key);
        b.Property<Guid>(key).ValueGeneratedNever();
        foreach (var p in typeof(T).GetProperties().Where(p => p.Name != "Schedule"))
        {
            var column = System.Text.RegularExpressions.Regex.Replace(p.Name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
            var mapped = b.Property(p.Name).HasColumnName(column);
            var type = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            if (type == typeof(Guid))
                mapped.HasColumnType("uuid");
            if (type == typeof(DateTimeOffset))
                mapped.HasColumnType("timestamp with time zone");
            if (type == typeof(int))
                mapped.HasColumnType("integer");
            if (type == typeof(bool))
                mapped.HasColumnType("boolean");
            if (type == typeof(long))
                mapped.HasColumnType("bigint");
        }
    }
}

public sealed class EventConfigurationMapping : IEntityTypeConfiguration<Event>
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
        b.Property(e => e.Visibility).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(e => e.VenueName).HasMaxLength(200);
        b.Property(e => e.AddressText).HasColumnType("text");
        b.Property(e => e.OnlineUrl).HasMaxLength(1000);
        b.Property(e => e.Version).IsConcurrencyToken();
        b.HasMany(e => e.Schedule).WithOne().HasForeignKey(i => i.EventId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(e => e.Schedule).HasField("_schedule").UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(e => new { e.TenantId, e.Status, e.StartsAt }).HasDatabaseName("ix_events_tenant_status_starts_at");
        b.ToTable("events", t =>
        {
            t.HasCheckConstraint("ck_events_status", "status IN ('DRAFT','PUBLISHED','OPEN','CLOSED','CANCELLED','COMPLETED')");
            t.HasCheckConstraint("ck_events_visibility", "visibility IN ('MEMBERS_ONLY','PUBLIC')");
            t.HasCheckConstraint("ck_events_capacity", "capacity IS NULL OR capacity > 0");
            t.HasCheckConstraint("ck_events_time", "starts_at < ends_at AND (registration_opens_at IS NULL OR registration_opens_at < starts_at) AND (registration_closes_at IS NULL OR registration_closes_at <= starts_at) AND (registration_opens_at IS NULL OR registration_closes_at IS NULL OR registration_opens_at < registration_closes_at)");
        });
    }
}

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

public sealed class EventRegistrationConfiguration : IEntityTypeConfiguration<EventRegistration>
{
    public void Configure(EntityTypeBuilder<EventRegistration> b)
    {
        EventColumns.Map(b, "event_registrations", nameof(EventRegistration.RegistrationId));
        b.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(r => r.Version).IsConcurrencyToken();
        b.HasOne<Event>().WithMany().HasForeignKey(r => r.EventId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.EventId, r.AccountId }).IsUnique().HasFilter("status <> 'CANCELLED'").HasDatabaseName("ux_event_registrations_event_account");
        b.HasIndex(r => new { r.EventId, r.Status }).HasDatabaseName("ix_event_registrations_event_status");
        b.ToTable("event_registrations", t => t.HasCheckConstraint("ck_event_registration_status", "status IN ('PENDING_PAYMENT','CONFIRMED','CANCELLED','WAITLISTED')"));
    }
}
