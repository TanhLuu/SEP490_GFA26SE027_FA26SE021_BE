using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class MeetingConfiguration : IEntityTypeConfiguration<Meeting>
{
    public void Configure(EntityTypeBuilder<Meeting> builder)
    {
        builder.ToTable("Meeting");
        builder.HasKey(x => x.MeetingId);
        builder.Property(x => x.RequestHash).HasMaxLength(64);
        builder.HasIndex(x => new { x.CreatedByAccountId, x.ClientRequestId }).IsUnique();
        builder.Property(x => x.Title).HasMaxLength(250).IsRequired();
        builder.Property(x => x.Description).HasColumnType("text");
        builder.Property(x => x.MeetingType).HasMaxLength(20).IsRequired();
        builder.Property(x => x.LocationText).HasColumnType("text");
        builder.Property(x => x.MeetingUrl).HasMaxLength(1000);
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.StartsAt).HasColumnType("timestamp with time zone");
        builder.Property(x => x.EndsAt).HasColumnType("timestamp with time zone");
        builder.Property(x => x.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(x => x.Version).HasColumnType("bigint").HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
    }
}
