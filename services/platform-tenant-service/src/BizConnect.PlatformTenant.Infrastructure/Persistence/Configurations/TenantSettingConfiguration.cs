using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantSettingConfiguration : IEntityTypeConfiguration<TenantSetting>
{
    public void Configure(EntityTypeBuilder<TenantSetting> builder)
    {
        builder.ToTable("tenant_settings");
        builder.HasKey(setting => setting.TenantSettingId);

        builder.Property(setting => setting.TenantSettingId)
            .HasColumnName("tenant_setting_id")
            .ValueGeneratedNever();
        builder.Property(setting => setting.TenantId)
            .HasColumnName("tenant_id")
            .IsRequired();
        builder.Property(setting => setting.SettingKey)
            .HasColumnName("setting_key")
            .HasMaxLength(120)
            .IsRequired();
        builder.Property(setting => setting.SettingValue)
            .HasColumnName("setting_value")
            .IsRequired();
        builder.Property(setting => setting.ValueType)
            .HasColumnName("value_type")
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.Property(setting => setting.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasOne(setting => setting.Tenant)
            .WithMany(tenant => tenant.Settings)
            .HasForeignKey(setting => setting.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(setting => new { setting.TenantId, setting.SettingKey })
            .IsUnique()
            .HasDatabaseName("ux_tenant_settings_tenant_id_setting_key");
    }
}
