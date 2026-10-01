using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantBrandingConfiguration : IEntityTypeConfiguration<TenantBranding>
{
    public void Configure(EntityTypeBuilder<TenantBranding> builder)
    {
        builder.ToTable("tenant_branding");
        builder.HasKey(branding => branding.TenantId);

        builder.Property(branding => branding.TenantId)
            .HasColumnName("tenant_id")
            .ValueGeneratedNever();
        builder.Property(branding => branding.LogoObjectKey)
            .HasColumnName("logo_object_key")
            .HasMaxLength(500);
        builder.Property(branding => branding.FaviconObjectKey)
            .HasColumnName("favicon_object_key")
            .HasMaxLength(500);
        builder.Property(branding => branding.PrimaryColor)
            .HasColumnName("primary_color")
            .HasMaxLength(20);
        builder.Property(branding => branding.SecondaryColor)
            .HasColumnName("secondary_color")
            .HasMaxLength(20);
        builder.Property(branding => branding.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasOne(branding => branding.Tenant)
            .WithOne(tenant => tenant.Branding)
            .HasForeignKey<TenantBranding>(branding => branding.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
