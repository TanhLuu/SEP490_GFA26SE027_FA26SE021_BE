using BizConnect.IAM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.IAM.Infrastructure.Persistence.Configurations;

public sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("device", table =>
        {
        });
        builder.HasKey(x => x.DeviceId).HasName("pk_device");
        builder.Property(x => x.DeviceId).HasColumnName("device_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(x => x.AccountId).HasColumnName("account_id").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.DeviceIdentifierHash).HasColumnName("device_identifier_hash").HasColumnType("bytea").IsRequired();
        builder.Property(x => x.DeviceName).HasColumnName("device_name").HasColumnType("character varying(150)").HasMaxLength(150);
        builder.Property(x => x.Platform).HasColumnName("platform").HasColumnType("character varying(50)").HasMaxLength(50);
        builder.Property(x => x.Browser).HasColumnName("browser").HasColumnType("character varying(80)").HasMaxLength(80);
        builder.Property(x => x.FirstSeenAt).HasColumnName("first_seen_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.LastSeenAt).HasColumnName("last_seen_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(x => x.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_device_account_id");
        builder.HasIndex(x => new { x.AccountId, x.DeviceIdentifierHash }).HasDatabaseName("ux_device_account_id_device_identifier_hash").IsUnique();
    }
}
