using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyContactConfiguration : IEntityTypeConfiguration<CompanyContact>
{
    public void Configure(EntityTypeBuilder<CompanyContact> builder)
    {
        builder.ToTable("CompanyContact", table =>
        {
            table.HasCheckConstraint("CK_CompanyContact_contact_type", "\"contact_type\" IN ('EMAIL', 'PHONE', 'ADDRESS', 'WEBSITE', 'OTHER')");
            table.HasCheckConstraint("CK_CompanyContact_visibility_level", "\"visibility_level\" IN ('PUBLIC', 'ASSOCIATION_MEMBERS', 'CONNECTED_ONLY', 'PRIVATE')");
        });
        builder.HasKey(entity => entity.CompanyContactId);
        builder.Property(entity => entity.CompanyContactId).HasColumnName("company_contact_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired();
        builder.Property(entity => entity.ContactType).HasColumnName("contact_type").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.Label).HasColumnName("label").HasColumnType("varchar(100)").HasMaxLength(100);
        builder.Property(entity => entity.Value).HasColumnName("value").HasColumnType("text").IsRequired();
        builder.Property(entity => entity.IsPrimary).HasColumnName("is_primary").HasColumnType("boolean").IsRequired();
        builder.Property(entity => entity.VisibilityLevel).HasColumnName("visibility_level").HasColumnType("varchar(40)").HasConversion<string>().IsRequired().HasMaxLength(40);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.HasOne<Company>().WithMany().HasForeignKey(entity => entity.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(entity => new { entity.CompanyId, entity.ContactType });
    }
}
