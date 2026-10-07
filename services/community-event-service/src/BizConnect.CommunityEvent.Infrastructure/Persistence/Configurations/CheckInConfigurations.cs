using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Configurations;

public sealed class CheckInTokenConfiguration : IEntityTypeConfiguration<CheckInToken>
{
    public void Configure(EntityTypeBuilder<CheckInToken> b)
    {
        EventColumns.Map(b, "checkin_tokens", nameof(CheckInToken.CheckInTokenId));
        b.Property(t => t.TokenHash).HasColumnType("bytea").IsRequired();
        b.HasIndex(t => t.TokenHash).IsUnique().HasDatabaseName("ux_checkin_tokens_token_hash");
        b.HasOne<EventRegistration>().WithMany().HasForeignKey(t => t.RegistrationId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class AttendanceConfiguration : IEntityTypeConfiguration<Attendance>
{
    public void Configure(EntityTypeBuilder<Attendance> b)
    {
        EventColumns.Map(b, "attendances", nameof(Attendance.AttendanceId));
        b.Property(a => a.Method).HasMaxLength(20).IsRequired();
        b.HasIndex(a => new { a.EventId, a.RegistrationId }).IsUnique().HasDatabaseName("ux_attendances_event_registration");
        b.HasOne<Event>().WithMany().HasForeignKey(a => a.EventId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<EventRegistration>().WithMany().HasForeignKey(a => a.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("attendances", t => t.HasCheckConstraint("ck_attendance_method", "method IN ('QR','MANUAL','OFFLINE_SYNC')"));
    }
}
public sealed class OfflineCheckInOperationConfiguration : IEntityTypeConfiguration<OfflineCheckInOperation>
{
    public void Configure(EntityTypeBuilder<OfflineCheckInOperation> b)
    {
        EventColumns.Map(b, "offline_checkin_operations", nameof(OfflineCheckInOperation.ClientOperationId));
        b.Property(o => o.DeviceId).HasMaxLength(150).IsRequired(); b.Property(o => o.Result).HasMaxLength(20).IsRequired();
        b.HasOne<Event>().WithMany().HasForeignKey(o => o.EventId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<EventRegistration>().WithMany().HasForeignKey(o => o.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("offline_checkin_operations", t => t.HasCheckConstraint("ck_offline_checkin_result", "result IN ('ACCEPTED','DUPLICATE','REJECTED')"));
    }
}
