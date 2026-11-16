using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class ConnectionHistoryConfiguration : IEntityTypeConfiguration<ConnectionHistory>
{
    public void Configure(EntityTypeBuilder<ConnectionHistory> builder)
    {
        builder.ToTable("ConnectionHistory");
        builder.HasKey(x => x.ConnectionHistoryId);
        builder.Property(x => x.FromStatus).HasMaxLength(20);
        builder.Property(x => x.ToStatus).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Reason).HasColumnType("text");
        builder.HasIndex(x => new { x.ConnectionId, x.OccurredAt });
        builder.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in builder.Metadata.GetProperties())
        {
            var scalar = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (scalar == typeof(Guid)) property.SetColumnType("uuid");
            if (scalar == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
        }
    }
}
