using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantLandingSettingsConfiguration : IEntityTypeConfiguration<TenantLandingSettings>
{
    public void Configure(EntityTypeBuilder<TenantLandingSettings> builder)
    {
        builder.ToTable("tenant_landing_settings", table =>
            table.HasCheckConstraint("ck_tenant_landing_settings_tagline", "tagline IS NULL OR char_length(tagline) <= 200"));
        builder.HasKey(settings => settings.TenantId);
        builder.Property(settings => settings.TenantId).HasColumnName("tenant_id").ValueGeneratedNever();
        builder.Property(settings => settings.Tagline).HasColumnName("tagline").HasMaxLength(200);
        builder.Property(settings => settings.ShowMemberCount).HasColumnName("show_member_count");
        builder.Property(settings => settings.ShowPackages).HasColumnName("show_packages");
        builder.Property(settings => settings.ShowEvents).HasColumnName("show_events");
        builder.Property(settings => settings.ShowNews).HasColumnName("show_news");
        builder.Property(settings => settings.ShowFeaturedMembers).HasColumnName("show_featured_members");
        builder.Property(settings => settings.Version).HasColumnName("version").IsConcurrencyToken();
        builder.Property(settings => settings.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone");
        builder.HasOne<Tenant>().WithOne().HasForeignKey<TenantLandingSettings>(settings => settings.TenantId).OnDelete(DeleteBehavior.Cascade);
    }
}
