using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Configurations;

public sealed class ConnectionContextConfiguration : IEntityTypeConfiguration<ConnectionContext>
{
    public void Configure(EntityTypeBuilder<ConnectionContext> builder)
    {
        builder.ToTable("ConnectionContext");
        builder.HasKey(x => x.ConnectionContextId);
        builder.Property(x => x.SourceType).HasMaxLength(30).IsRequired();
        builder.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
        foreach (var property in builder.Metadata.GetProperties())
        {
            var scalar = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
            if (scalar == typeof(Guid)) property.SetColumnType("uuid");
            if (scalar == typeof(DateTimeOffset)) property.SetColumnType("timestamp with time zone");
        }
    }
}
