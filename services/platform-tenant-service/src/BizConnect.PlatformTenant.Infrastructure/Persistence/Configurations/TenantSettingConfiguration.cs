using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantSettingConfiguration : IEntityTypeConfiguration<TenantSetting>
{
    public void Configure(EntityTypeBuilder<TenantSetting> builder)
    {
        builder.ToTable("tenant_settings", table => table.HasCheckConstraint("ck_tenant_settings_feature_key",
            @"setting_key ~ '^feature\.[A-Z][A-Z0-9_]*\.enabled$'"));
        builder.HasKey(setting => setting.TenantSettingId);
        builder.Property(setting => setting.TenantSettingId).HasColumnName("tenant_setting_id").ValueGeneratedNever();
        builder.Property(setting => setting.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(setting => setting.SettingKey).HasColumnName("setting_key").HasMaxLength(120).IsRequired();
        builder.Property(setting => setting.IsEnabled).HasColumnName("is_enabled").IsRequired();
        builder.Property(setting => setting.UpdatedAt).HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone").IsRequired();
        builder.HasOne(setting => setting.Tenant).WithMany().HasForeignKey(setting => setting.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(setting => new { setting.TenantId, setting.SettingKey }).IsUnique()
            .HasDatabaseName("ux_tenant_settings_tenant_id_setting_key");
    }
}
