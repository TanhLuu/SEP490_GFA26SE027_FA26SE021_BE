using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class MeetingHistoryConfiguration : IEntityTypeConfiguration<MeetingHistory>
{
    public void Configure(EntityTypeBuilder<MeetingHistory> builder)
    {
        builder.ToTable("MeetingHistory");
        builder.HasKey(x => x.MeetingHistoryId);
        builder.Property(x => x.EventType).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Details).HasColumnType("text");
        builder.Property(x => x.OccurredAt).HasColumnType("timestamp with time zone");
        builder.HasOne<Meeting>().WithMany().HasForeignKey(x => x.MeetingId).OnDelete(DeleteBehavior.Restrict);
    }
}
