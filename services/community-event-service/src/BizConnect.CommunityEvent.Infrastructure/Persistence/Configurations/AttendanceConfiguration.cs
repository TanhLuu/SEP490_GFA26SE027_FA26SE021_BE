using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class AttendanceConfiguration : IEntityTypeConfiguration<Attendance>
{
    public void Configure(EntityTypeBuilder<Attendance> b)
    {
        EventColumns.Map(b, "attendances", nameof(Attendance.AttendanceId));
        b.Property(a => a.Method).HasConversion<string>().HasMaxLength(20).IsRequired();
        b.Property(a => a.RevokeReason).HasMaxLength(500);
        // Registration lists, duplicates, attendance counts and engagement all use the active record.
        b.HasQueryFilter(a => a.RevokedAt == null);
        b.HasIndex(a => new { a.EventId, a.RegistrationId }).IsUnique().HasFilter("revoked_at IS NULL").HasDatabaseName("ux_attendances_event_registration");
        b.HasOne<Event>().WithMany().HasForeignKey(a => a.EventId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<EventRegistration>().WithMany().HasForeignKey(a => a.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("attendances", t => t.HasCheckConstraint("ck_attendance_method", "method IN ('QR','MANUAL','OFFLINE_SYNC')"));
    }
}
