using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence;

internal static class MeetingModel
{
    public static void Configure(ModelBuilder model)
    {
        var m = model.Entity<Meeting>(); m.ToTable("Meeting"); m.HasKey(x => x.MeetingId);
        m.Property(x => x.Title).HasMaxLength(250).IsRequired();
        m.Property(x => x.Description).HasColumnType("text");
        m.Property(x => x.MeetingType).HasMaxLength(20).IsRequired();
        m.Property(x => x.LocationText).HasColumnType("text");
        m.Property(x => x.MeetingUrl).HasMaxLength(1000);
        m.Property(x => x.Status).HasMaxLength(20).IsRequired();
        m.Property(x => x.StartsAt).HasColumnType("timestamp with time zone");
        m.Property(x => x.EndsAt).HasColumnType("timestamp with time zone");
        m.Property(x => x.CreatedAt).HasColumnType("timestamp with time zone");
        m.Property(x => x.Version).HasColumnType("bigint").HasDefaultValue(0L).IsConcurrencyToken();
        m.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
        var p = model.Entity<MeetingParticipant>(); p.ToTable("MeetingParticipant"); p.HasKey(x => x.MeetingParticipantId);
        p.Property(x => x.ResponseStatus).HasMaxLength(20).IsRequired();
        p.Property(x => x.RespondedAt).HasColumnType("timestamp with time zone");
        p.HasIndex(x => new { x.MeetingId, x.AccountId }).IsUnique();
        p.HasOne<Meeting>().WithMany().HasForeignKey(x => x.MeetingId).OnDelete(DeleteBehavior.Restrict);
        var h = model.Entity<MeetingHistory>(); h.ToTable("MeetingHistory"); h.HasKey(x => x.MeetingHistoryId);
        h.Property(x => x.EventType).HasMaxLength(30).IsRequired();
        h.Property(x => x.Details).HasColumnType("text");
        h.Property(x => x.OccurredAt).HasColumnType("timestamp with time zone");
        h.HasOne<Meeting>().WithMany().HasForeignKey(x => x.MeetingId).OnDelete(DeleteBehavior.Restrict);
    }
}

