using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class ConnectionConfiguration : IEntityTypeConfiguration<Connection>
{
    public void Configure(EntityTypeBuilder<Connection> builder)
    {
        builder.ToTable("Connection");
        builder.HasKey(x => x.ConnectionId);
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Version).HasColumnType("bigint").HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasIndex(x => new { x.CompanyAId, x.CompanyBId }).IsUnique();
        builder.HasIndex(x => x.Status);
        foreach (var property in builder.Metadata.GetProperties())
        {
            var scalar = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (scalar == typeof(Guid)) property.SetColumnType("uuid");
            if (scalar == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
        }
    }
}
