using BizConnect.PlatformTenant.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Configurations;

public sealed class TenantProfileConfiguration : IEntityTypeConfiguration<TenantProfile>
{
    public void Configure(EntityTypeBuilder<TenantProfile> builder)
    {
        builder.ToTable("tenant_profiles");
        builder.ToTable("tenant_profiles", t => {
            t.HasCheckConstraint("ck_tenant_profiles_phone_format", "contact_phone IS NULL OR (length(contact_phone) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(contact_phone,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = '' AND contact_phone LIKE '0%')");
            t.HasCheckConstraint("ck_tenant_profiles_address_length", "address_text IS NULL OR length(address_text) <= 500");
            t.HasCheckConstraint("ck_tenant_profiles_description_length", "description IS NULL OR length(description) <= 4000");
        });
        builder.HasKey(profile => profile.TenantId);

        builder.Property(profile => profile.TenantId)
            .HasColumnName("tenant_id")
            .ValueGeneratedNever();
        builder.Property(profile => profile.DisplayName)
            .HasColumnName("display_name")
            .HasMaxLength(255)
            .IsRequired();
        builder.Property(profile => profile.ShortName)
            .HasColumnName("short_name")
            .HasMaxLength(100);
        builder.Property(profile => profile.Description).HasColumnName("description");
        builder.Property(profile => profile.ContactEmail)
            .HasColumnName("contact_email")
            .HasMaxLength(320);
        builder.Property(profile => profile.ContactPhone)
            .HasColumnName("contact_phone")
            .HasMaxLength(30);
        builder.Property(profile => profile.AddressText).HasColumnName("address_text");
        builder.Property(profile => profile.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired();

        builder.HasOne(profile => profile.Tenant)
            .WithOne(tenant => tenant.Profile)
            .HasForeignKey<TenantProfile>(profile => profile.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
