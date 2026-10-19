using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BizConnect.CompanyMembership.Infrastructure.Persistence.Configurations;

public sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("Company", table =>
        {
            table.HasCheckConstraint("CK_Company_status", "\"status\" IN ('PENDING_VERIFICATION', 'ACTIVE', 'SUSPENDED', 'DEACTIVATED')");
        });
        builder.HasKey(entity => entity.CompanyId);
        builder.ToTable("Company", t => {
            t.HasCheckConstraint("CK_Company_tax_format", "length(tax_id) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(tax_id,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = ''");
            t.HasCheckConstraint("CK_Company_phone_format", "phone IS NULL OR (length(phone) = 10 AND replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(phone,'0',''),'1',''),'2',''),'3',''),'4',''),'5',''),'6',''),'7',''),'8',''),'9','') = '' AND phone LIKE '0%')");
        });
        builder.Property(entity => entity.CompanyId).HasColumnName("company_id").HasColumnType("uuid").IsRequired().ValueGeneratedNever();
        builder.Property(entity => entity.TaxId).HasColumnName("tax_id").HasColumnType("varchar(50)").IsRequired().HasMaxLength(50);
        builder.Property(entity => entity.LegalName).HasColumnName("legal_name").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
        builder.Property(entity => entity.DisplayName).HasColumnName("display_name").HasColumnType("varchar(255)").IsRequired().HasMaxLength(255);
        builder.Property(entity => entity.Email).HasColumnName("email").HasColumnType("varchar(320)").HasMaxLength(320);
        builder.Property(entity => entity.Phone).HasColumnName("phone").HasColumnType("varchar(50)").HasMaxLength(50);
        builder.Property(entity => entity.Address).HasColumnName("address").HasColumnType("varchar(500)").HasMaxLength(500);
        builder.Property(entity => entity.Status).HasColumnName("status").HasColumnType("varchar(30)").HasConversion<string>().IsRequired().HasMaxLength(30);
        builder.Property(entity => entity.FoundedDate).HasColumnName("founded_date").HasColumnType("date");
        builder.Property(entity => entity.StatusReason).HasColumnName("status_reason").HasColumnType("varchar(500)").HasMaxLength(500);
        builder.Property(entity => entity.StatusChangedAt).HasColumnName("status_changed_at").HasColumnType("timestamp with time zone");
        builder.Property(entity => entity.StatusChangedByAccountId).HasColumnName("status_changed_by_account_id").HasColumnType("uuid");
        builder.Property(entity => entity.Description).HasColumnName("description").HasColumnType("text");
        builder.Property(entity => entity.LogoObjectKey).HasColumnName("logo_object_key").HasColumnType("varchar(500)").HasMaxLength(500);
        builder.Property(entity => entity.PublicShowDescription).HasColumnName("public_show_description").HasColumnType("boolean").IsRequired().HasDefaultValue(true);
        builder.Property(entity => entity.PublicShowFoundedDate).HasColumnName("public_show_founded_date").HasColumnType("boolean").IsRequired().HasDefaultValue(true);
        builder.Property(entity => entity.PublicShowEmail).HasColumnName("public_show_email").HasColumnType("boolean").IsRequired().HasDefaultValue(false);
        builder.Property(entity => entity.PublicShowPhone).HasColumnName("public_show_phone").HasColumnType("boolean").IsRequired().HasDefaultValue(false);
        builder.Property(entity => entity.PublicShowAddress).HasColumnName("public_show_address").HasColumnType("boolean").IsRequired().HasDefaultValue(false);
        builder.Property(entity => entity.PublicShowRepresentative).HasColumnName("public_show_representative").HasColumnType("boolean").IsRequired().HasDefaultValue(false);
        builder.Property(entity => entity.VerifiedAt).HasColumnName("verified_at").HasColumnType("timestamptz");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(entity => entity.Version).HasColumnName("version").HasColumnType("bigint").IsRequired().HasDefaultValue(0L).IsConcurrencyToken();
        builder.HasIndex(entity => entity.TaxId).IsUnique();
    }
}
