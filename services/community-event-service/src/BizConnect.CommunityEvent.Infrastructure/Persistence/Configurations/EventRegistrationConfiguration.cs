using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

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
